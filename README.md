# Project Anima — Clara
<div align="center">
  <img src="model/ChatGPT Image Dec 1, 2026, 11_04_53 PM-1.png" alt="Clara character concept artwork" width="600" />
  <br>
  <i>Clara's concept artwork. Her in-app appearance uses a separate 3D VRM avatar.</i>
</div>
<br><br>

**Project Anima** is a personal desktop AI companion featuring **Clara**, a 3D anime-style character. It combines a local Python AI backend with a Unity interface for text and voice conversations.

**Status:** In development · Functional prototype  
**Platform:** Windows 11  
**Built using:** Unity, Python, Ollama, Qwen-3

## Currently working
<div align="center">
  <img src="model/stickers/Clara_Happy.png" alt="Clara chibi artwork" width="180" />
</div>

- **Text and voice chat:** Type messages or hold the microphone button to talk to Clara.
- **Local AI responses:** Ollama and LangChain generate replies using conversation history.
- **Speech:** faster-whisper transcribes your voice, and Kokoro TTS generates Clara's voice.
- **3D avatar:** Clara has idle and talking animations, facial expressions, and audio-based lip-sync.
- **Animation picker:** Use the running icon between Camera and Backgrounds to preview dances and poses. Clips play once and blend back into idle. Scroll or drag the picker when it has more than five clips.
- **Camera controls:** Rotate, zoom, or switch between face, upper-body, lower-body, and full-body views. The eye button switches Clara between tracking the camera and looking at a fixed point, including during animation playback.
- **Chat window:** Draggable, collapsible, and scrollable, with saved conversation history.
- **Custom backgrounds:** Choose PNG/JPG backgrounds from a thumbnail carousel. The selection is remembered.
- **Time awareness:** Clara can use the computer's current local date and time in conversation.
- **Proactive conversation:** Clara can occasionally start a follow-up, check in, or share a thought after a period of inactivity. A long-absence greeting is also implemented.

## How it works

| Unity frontend | Python backend |
| --- | --- |
| 3D VRM avatar and animations | Ollama language model |
| Chat interface and microphone recording | LangChain conversation flow |
| Backgrounds and camera controls | SQLite conversation history |
| Voice playback and lip-sync | faster-whisper speech recognition |
| Inactivity timer and UI controls | Kokoro text-to-speech |
| | FastAPI local HTTP endpoints |

Unity sends messages and recorded audio to the Python backend through a **local FastAPI server**. Python returns Clara's replies, transcriptions, and expression information. Unity displays and plays the results.

## Main tools

<div align="center">
  <img src="https://uxwing.com/wp-content/themes/uxwing/download/brands-and-social-media/unity-game-engine-icon.png" alt="" width="75" />
  <img src="https://upload.wikimedia.org/wikipedia/commons/thumb/c/c3/Python-logo-notext.svg/3840px-Python-logo-notext.svg.png" alt="" width="75" />
  <img src="https://images.seeklogo.com/logo-png/59/1/ollama-logo-png_seeklogo-593420.png" alt="" width="75" />
  <img src="https://qianwen-res.oss-accelerate-overseas.aliyuncs.com/logo_qwen3.png" alt="" height="75" />
</div>

**AI and Python:** Python, Ollama (Qwen3-based Clara model), LangChain, FastAPI, SQLite, faster-whisper, and Kokoro TTS.

**Unity:** Unity 2022.3.18f1 LTS, C#, UniVRM / VRM 1.0, TextMeshPro, Unity UI, Render Texture.

**Art and development:** Stable Diffusion (AUTOMATIC1111, Abyss Orange Mix), Visual Studio Code, Git, GitHub.

<div align="center">
  <img src="model/Clara Nervous Expression.png" alt="Clara nervously looking away" width="600" />
</div>

## Current roadmap

<div align="center">
  <img src="model/stickers/Clara_Crying.png" alt="Clara character concept artwork" width="180" />
</div>

### Completed

- [x] Unity sidebar, draggable chat window, and conversation history
- [x] Unity-to-Python API connection
- [x] Text chat, microphone recording, and speech transcription
- [x] Generated voice, lip-sync, facial expressions, and talking animation
- [x] Avatar camera controls and framing presets
- [x] Background image selector with saved selection
- [x] Current date/time context for Clara
- [x] Proactive follow-ups, check-ins, and spontaneous remarks
- [x] Adjustable inactivity timers and cooldowns

### Next steps

- [ ] Improve microphone feedback and add device selection
- [ ] Explore hands-free listening with voice activity detection
- [ ] Improve proactive messages to avoid repetitive topics
- [ ] Test and refine long-absence greetings
- [ ] Build an options/settings panel
- [ ] Add a compact desktop companion mode
- [ ] Improve startup and shutdown of local AI services
- [ ] Package a standalone Windows application

## Running the project

This is currently a **development project**, not a ready-to-install application.

1. Install Unity **2022.3.18f1 LTS** and open the Unity project.
2. Set up the Python environment and required packages.
3. Install Ollama and the local model used by Clara.
4. Start Ollama and the Kokoro TTS service.
5. Start the FastAPI backend:

   ```powershell
   python -m uvicorn api:app --host 127.0.0.1 --port 8001
   ```

6. Run the Unity application in the Editor.

The backend runs locally at `http://127.0.0.1:8001`. Full installation instructions and automated startup are still planned.

## Project files

Key Python files include:

| File | Purpose |
| --- | --- |
| `main.py` | AI conversation setup |
| `api.py` | FastAPI endpoints |
| `database.py` | Chat history |
| `char_personality.py` | Clara's personality |
| `system_context.py` | Local date and time |
| `speech_to_text.py` | Speech recognition |
| `tts_client.py` | Kokoro TTS connection |

The Unity project contains the UI, avatar, camera, microphone, chat, and proactive conversation controllers.

## Notes

- The main AI services run locally. No general computer-control permissions are needed for Clara's date/time awareness.
- Keep private conversation databases, virtual environments, API keys, and large model files out of Git.
- Check software and asset licenses before redistributing the project.

---

<div align="center">
  <img src="model/ChatGPT Image Dec 1, 2026, 11_04_53 PM-2.png" alt="" width="600" />
  <br>
  <i>Project Anima is an ongoing personal experiment in conversational AI and interactive characters.</i>
</div>
