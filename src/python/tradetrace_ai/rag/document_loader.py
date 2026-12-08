
from pathlib import Path


def load_document(file_path: str) -> str:
    """
    Read a Markdown knowledge-base document.
    """

    path = Path(file_path)

    if not path.exists():
        raise FileNotFoundError(
            f"Knowledge-base document not found: {path}"
        )

    content = path.read_text(encoding="utf-8")

    return content
