from datetime import datetime


def get_system_context() -> str:
    """Return approved local date/time information."""

    now = datetime.now().astimezone()

    hour = now.hour

    if 5 <= hour < 12:
        time_of_day = "morning"
    elif 12 <= hour < 17:
        time_of_day = "afternoon"
    elif 17 <= hour < 21:
        time_of_day = "evening"
    else:
        time_of_day = "night"

    return (
        f"Current local date: {now:%A, %B %d, %Y}\n"
        f"Current local time: {now:%I:%M %p}\n"
        f"UTC offset: {now:%z}\n"
        f"Time of day: {time_of_day}"
    )
