
from threading import Lock
import main as clara
import requests, os, tempfile
from fastapi import HTTPException, Response, File, UploadFile
from tts_client import generate_wav

from fastapi import FastAPI
from pydantic import BaseModel
from langchain_ollama import ChatOllama
from langchain_core.messages import HumanMessage, AIMessage, SystemMessage

import emoji, json, math, speech_to_text
from system_context import get_system_context
from datetime import datetime, timezone
from database import load_history, get_last_user_message_time


app = FastAPI(title="Clara Conversation API")

VALID_EMOTIONS = {
    "neutral",
    "happy",
    "sad",
    "angry",
    "relaxed",
    "surprised"
}

emotion_model = ChatOllama(
    model="clara-qwen",
    temperature=0,
    format="json"
)

EMOTION_PROMPT = """
You interpret Clara's intended facial expression.

Consider:
- The user's message.
- Relevant recent conversation context.
- Clara's actual generated response.
- The tone and emotional intent of Clara's response.

Choose exactly one emotion:
neutral, happy, sad, angry, relaxed, surprised.

Guidelines:
- Neutral: no clear emotional expression.
- Happy: happiness, amusement, playful teasing.
- Sad: sadness, sympathy, disappointment.
- Angry: frustration, irritation, disapproval.
- Relaxed: calmness, warmth, reassurance.
- Surprised: shock, curiosity, unexpected news.

Choose intensity between 0.0 and 1.0.
Prefer subtle expressions (0.3 to 0.6).
Use higher values only when emotionally appropriate.
Do not assume Clara feels the same emotion as the user.
Use neutral when uncertain.

Return ONLY a JSON object with these fields:
{
    "emotion": "neutral",
    "intensity": 0.0
}
"""

def determine_emotion(user_input, response_text):
    """Interpret Clara's expression using dialogue and context."""

    recent_context = [
        {
            "role": "user" if isinstance(msg, HumanMessage)
                    else "clara",
            "content": str(msg.content)
        }
        for msg in clara.chat_history[-4:]
    ]

    context = {
        "recent_conversation": recent_context,
        "user_message": user_input,
        "clara_response": response_text
    }

    try:
        result = emotion_model.invoke([
            SystemMessage(content=EMOTION_PROMPT),
            HumanMessage(content=json.dumps(context))
        ])

        data = json.loads(result.content)

        emotion = str(
            data.get("emotion", "neutral")
        ).lower().strip()

        if emotion not in VALID_EMOTIONS:
            emotion = "neutral"

        intensity = float(data.get("intensity", 0.0))

        if not math.isfinite(intensity):
            intensity = 0.0

        intensity = max(0.0, min(1.0, intensity))

        return emotion, intensity

    except Exception as error:
        print(f"Emotion interpretation failed: {error}")
        return "neutral", 0.0


# Prevent two requests from modifying conversation memory at once.
conversation_lock = Lock()


class ChatRequest(BaseModel):
    message: str


class ChatResponse(BaseModel):
    response: str
    emotion: str = "neutral"
    intensity: float = 0.0


@app.get("/health")
def health():
    return {"status": "online"}


@app.get("/history")
def history():
    messages = load_history(limit=50)

    return {
        "messages": [
            {
                "role": "user" if isinstance(msg, HumanMessage)
                        else "clara",
                "content": msg.content
            }
            for msg in messages
        ]
    }


@app.post("/chat", response_model=ChatResponse)
def chat(request: ChatRequest):
    user_input = request.message.strip()

    if not user_input:
        return ChatResponse(
            response="",
            emotion="neutral",
            intensity=0.0
            )

    with conversation_lock:
        # Reuse the existing LangChain prompt and Ollama model.
        result = clara.chain.invoke({
            "history": clara.chat_history,
            "user_input": user_input,
            "system_context": get_system_context
        })

        response_text = emoji.replace_emoji(
            result.content,
            replace=""
        ).strip()

        emotion, intensity = determine_emotion(
            user_input,
            response_text
        )

        # Save both messages to SQLite.
        clara.save_message("human", user_input)
        clara.save_message("ai", response_text)

        # Update the in-memory LangChain history.
        clara.chat_history.append(
            HumanMessage(content=user_input)
        )
        clara.chat_history.append(
            AIMessage(content=response_text)
        )

    return ChatResponse(
        response=response_text,
        emotion=emotion,
        intensity=intensity
        )


@app.post("/tts")
def text_to_speech(request: ChatRequest):
    text = request.message.strip()

    if not text:
        raise HTTPException(
            status_code=400,
            detail="No text provided"
        )

    try:
        wav_data = generate_wav(text)

        return Response(
            content=wav_data,
            media_type="audio/wav"
        )

    except requests.RequestException as error:
        raise HTTPException(
            status_code=502,
            detail=f"Kokoro TTS failed: {error}"
        )


@app.post("/transcribe")
def transcribe_audio(file: UploadFile = File(...)):
    """Receive a WAV recording from Unity and transcribe it."""

    if not file.filename or not file.filename.lower().endswith(".wav"):
        raise HTTPException(
            status_code=400,
            detail="Expected a WAV audio file."
        )

    temporary_path = None

    try:
        # Save to a temporary WAV file for faster-whisper.
        with tempfile.NamedTemporaryFile(
            suffix=".wav",
            delete=False
        ) as temporary_file:

            temporary_path = temporary_file.name

            # Limit uploads to 10 MB for this first version.
            audio_data = file.file.read(10 * 1024 * 1024 + 1)

            if len(audio_data) > 10 * 1024 * 1024:
                raise HTTPException(
                    status_code=413,
                    detail="Audio file is too large."
                )

            if not audio_data:
                raise HTTPException(
                    status_code=400,
                    detail="Empty recording."
                )

            temporary_file.write(audio_data)

        # Reuse your existing faster-whisper function.
        transcription = speech_to_text.transcribe_audio(
            temporary_path
        ).strip()

        return {"text": transcription}

    except HTTPException:
        raise

    except Exception as error:
        print(f"Transcription failed: {error}")

        raise HTTPException(
            status_code=500,
            detail="Audio transcription failed."
        )

    finally:
        file.file.close()

        if temporary_path and os.path.exists(temporary_path):
            os.remove(temporary_path)


class ProactiveRequest(BaseModel):
    mode: str


class ProactiveResponse(BaseModel):
    generated: bool = False
    response: str = ""
    emotion: str = "neutral"
    intensity: float = 0.0


PROACTIVE_INSTRUCTIONS = {
    "follow_up": (
        "Start a natural follow-up conversation based on a specific "
        "topic in the recent conversation history. Ask one relevant "
        "question or make one related observation. If there is no "
        "useful topic, simply start a casual conversation."
    ),

    "check_in": (
        "The user has been quiet for a while. Make a short, casual "
        "check-in. You might wonder whether they are tired, bored, "
        "busy, or still around. Do not assume they are upset. "
        "Do not sound worried or demanding."
    ),

    "observation": (
        "Initiate a conversation with an ordinary spontaneous thought. "
        "It can relate to your hobbies, interests, or something "
        "you've been thinking about. You may ask a question, "
        "but you don't have to."
    ),

    "reunion": (
        "The user has returned after a long absence. "
        "Greet them warmly and naturally. Acknowledge that it has "
        "been a while, without guilt-tripping them or demanding "
        "an explanation. You may ask how they have been."
    )
}


def days_since_last_user_message():
    last_time = get_last_user_message_time()

    if last_time is None:
        return None

    elapsed = datetime.now(timezone.utc) - last_time
    return max(0.0, elapsed.total_seconds() / 86400.0)


@app.get("/proactive/status")
def proactive_status():
    days = days_since_last_user_message()

    return {
        "days_since_user": days,
        "reunion_eligible": (
            days is not None and days >= 14
        )
    }


@app.post("/proactive", response_model=ProactiveResponse)
def generate_proactive(request: ProactiveRequest):
    mode = request.mode.strip().lower()

    if mode not in PROACTIVE_INSTRUCTIONS:
        raise HTTPException(
            status_code=400,
            detail="Unsupported proactive mode."
        )

    with conversation_lock:
        days = days_since_last_user_message()

        # Reunion messages require a genuine long absence.
        if mode == "reunion":
            if days is None or days < 14:
                return ProactiveResponse()

        instruction = PROACTIVE_INSTRUCTIONS[mode]

        if mode == "reunion":
            instruction += (
                f"\nIt has been approximately {int(days)} "
                "days since the user's last message."
            )

        instruction += (
            "\nYou are initiating this conversation yourself. "
            "This is an internal application instruction, "
            "not something the user said. "
            "Do not acknowledge the instruction. "
            "Write only Clara's actual spoken dialogue. "
            "Keep it concise and consistent with your personality."
        )

        # Reuse the existing conversation pipeline.
        # The instruction is NOT saved as a user message.
        result = clara.chain.invoke({
            "history": clara.chat_history,
            "user_input": instruction,
            "system_context": get_system_context()
        })

        response_text = emoji.replace_emoji(
            str(result.content),
            replace=""
        ).strip()

        if not response_text:
            return ProactiveResponse()

        # Reuse the contextual emotion interpreter.
        emotion, intensity = determine_emotion(
            instruction,
            response_text
        )

        # Save only Clara's actual generated dialogue.
        clara.save_message("ai", response_text)

        clara.chat_history.append(
            AIMessage(content=response_text)
        )

        return ProactiveResponse(
            generated=True,
            response=response_text,
            emotion=emotion,
            intensity=intensity
        )