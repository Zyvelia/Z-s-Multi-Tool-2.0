from pathlib import Path
import json, xml.etree.ElementTree as ET

root = Path(__file__).resolve().parents[1]
module = root / "Modules/SecureVault"
ui = (module / "VaultWindow.cs").read_text(encoding="utf-8")
generator = (module / "PasswordStudio.cs").read_text(encoding="utf-8")
manifest = json.loads((module / "manifest.json").read_text(encoding="utf-8"))
project = ET.parse(module / "ZSecureVault.csproj")

assert "Unexpected generator output was blocked. No password was changed." in ui
assert "generated.Length!=count" in ui
assert "generated.Length>128" in ui
assert "parts.Length!=count" in ui
assert "parts.Any(word=>word.Length<4||word.Length>8||word.Any(c=>!char.IsAsciiLetter(c)))" in ui
assert "RandomNumberGenerator.GetInt32(alphabet.Length)" in generator
assert "RandomNumberGenerator.GetInt32(words.Length)" in generator
assert manifest["version"] == "2.1.3"
assert project.find(".//Version").text == "2.1.3"
print("PASS: Secure Vault blocks oversized/script-like generator output before it reaches the password field.")
