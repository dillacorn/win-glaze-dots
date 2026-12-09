"""Check README repository-relative Markdown link targets."""
import re
from pathlib import Path

root = Path(__file__).resolve().parents[1]
body = (root / "README.md").read_text(encoding="utf-8")
for url in re.findall(r"\]\(([^)\s]+)\)", body):
    if url.startswith(("https://", "http://", "mailto:", "#")):
        continue
    target = url.split("#", 1)[0]
    path = (root / target).resolve()
    if not path.is_relative_to(root) or not path.exists():
        raise SystemExit(f"Invalid README link: {url}")
print("PASS: README local link targets")
