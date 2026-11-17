"""Prepare a trusted localhost certificate for the local Compose stack."""

from pathlib import Path
import re
import secrets
import subprocess


repository_root = Path(__file__).resolve().parent.parent
env_path = repository_root / ".env"
if not env_path.is_file():
    raise SystemExit("Copy .env.example to .env and configure the application settings first.")

certificate_directory = repository_root / ".certificates"
certificate_directory.mkdir(exist_ok=True)
password = secrets.token_hex(32)
subprocess.run(
    ["dotnet", "dev-certs", "https", "--export-path", str(certificate_directory / "localhost.pfx"),
     "--password", password, "--trust"],
    check=True,
)
# Without --password or --no-password, PEM export contains only the public certificate.
subprocess.run(
    ["dotnet", "dev-certs", "https", "--export-path", str(certificate_directory / "localhost.crt"),
     "--format", "Pem"],
    check=True,
)

env_content = env_path.read_text(encoding="utf-8")
pattern = r"(?m)^HTTPS_CERTIFICATE_PASSWORD=.*$"
if re.search(pattern, env_content):
    env_content = re.sub(pattern, f"HTTPS_CERTIFICATE_PASSWORD={password}", env_content)
else:
    env_content = env_content.rstrip() + f"\nHTTPS_CERTIFICATE_PASSWORD={password}\n"
if not re.search(r"(?m)^API_HTTPS_PORT=", env_content):
    env_content = env_content.rstrip() + "\nAPI_HTTPS_PORT=7109\n"
env_path.write_text(env_content, encoding="utf-8")

print("Configured the development HTTPS certificate and its password in .env.")
print("Run docker compose up --build -d to apply the configuration.")
