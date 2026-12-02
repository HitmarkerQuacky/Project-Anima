import sqlite3
from langchain_core.messages import HumanMessage, AIMessage
from datetime import datetime, timezone

DB_PATH = "clara.db"


def initialize_database():
    """Create the messages table if it doesn't exist."""
    with sqlite3.connect(DB_PATH) as connection:
        connection.execute("""
            CREATE TABLE IF NOT EXISTS messages (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                role TEXT NOT NULL,
                content TEXT NOT NULL,
                timestamp DATETIME DEFAULT CURRENT_TIMESTAMP
            )
        """)


def save_message(role, content):
    """Save one message to the database."""
    with sqlite3.connect(DB_PATH) as connection:
        connection.execute(
            "INSERT INTO messages (role, content) VALUES (?, ?)",
            (role, content)
        )


def load_history(limit=20):
    """Load saved messages as LangChain message objects."""
    with sqlite3.connect(DB_PATH) as connection:
        rows = connection.execute("""
            SELECT role, content FROM (
                SELECT id, role, content
                FROM messages
                ORDER BY id DESC
                LIMIT ?
            ) ORDER BY id ASC
        """, (limit,)).fetchall()

    history = []

    for role, content in rows:
        if role == "human":
            history.append(HumanMessage(content=content))
        elif role == "ai":
            history.append(AIMessage(content=content))

    return history


def reset_history():
    with sqlite3.connect(DB_PATH) as connection:
        connection.execute("DELETE FROM messages")


def get_last_user_message_time():
    """Return the timestamp of the most recent user message."""

    with sqlite3.connect(DB_PATH) as connection:
        row = connection.execute(
            """
            SELECT timestamp
            FROM messages
            WHERE role IN ('human', 'user')
            ORDER BY id DESC
            LIMIT 1
            """
        ).fetchone()

    if row is None:
        return None

    # SQLite CURRENT_TIMESTAMP uses UTC without a timezone suffix.
    timestamp = datetime.fromisoformat(
        row[0].replace(" ", "T")
    )

    if timestamp.tzinfo is None:
        timestamp = timestamp.replace(tzinfo=timezone.utc)

    return timestamp.astimezone(timezone.utc)

