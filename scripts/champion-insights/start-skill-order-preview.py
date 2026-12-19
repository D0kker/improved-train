"""Start only the private skill-order preview using existing runtime secrets.

No credentials are printed or written. PostgreSQL is reused read-only; shared
containers and crawler configuration are never recreated by this project.
"""
import argparse
import json
import os
from pathlib import Path
import subprocess

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("api_image", nargs="?", default="echo-skill-order-api:validation")
parser.add_argument("web_image", nargs="?", default="echo-skill-order-web:validation")
parser.add_argument("--source-api", default="echo-task113-sandbox-api-1")
args = parser.parse_args()
root = Path(__file__).resolve().parents[2]

source = json.loads(subprocess.check_output(["docker", "inspect", args.source_api]))[0]
settings = dict(entry.split("=", 1) for entry in source["Config"]["Env"])
connection = settings["BuildIntelligence__PostgreSql__ConnectionString"]
password_path = settings["BuildIntelligence__PostgreSql__PasswordFile"]
mount = next(
    entry for entry in source["Mounts"]
    if password_path == entry["Destination"]
    or password_path.startswith(entry["Destination"].rstrip("/") + "/")
)
relative = password_path.removeprefix(mount["Destination"]).lstrip("/")
password_source = Path(mount["Source"]) / relative if relative else Path(mount["Source"])
if not password_source.is_file():
    raise RuntimeError("The source API must have an existing mounted PostgreSQL password file.")

runtime_environment = os.environ.copy()
runtime_environment.update({
    "ECHO_SKILL_API_IMAGE": args.api_image,
    "ECHO_SKILL_WEB_IMAGE": args.web_image,
    "ECHO_SKILL_PG_CONNECTION": connection + ";Maximum Pool Size=8;Minimum Pool Size=0;Application Name=echo-skill-order-preview",
    "ECHO_SKILL_PG_PASSWORD_SOURCE": str(password_source),
})
compose = [
    "docker", "compose", "-f",
    str(root / "infrastructure/compose/skill-order-preview.json"),
]
subprocess.run(compose + ["config", "--quiet"], env=runtime_environment, check=True)
subprocess.run(
    compose + ["up", "-d", "--no-build", "--pull", "never", "--wait", "--wait-timeout", "120"],
    env=runtime_environment, check=True,
)
print("Private read-only preview ready; credentials were not printed or persisted.")
