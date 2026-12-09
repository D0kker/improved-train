#!/usr/bin/env python3
"""Run a loopback-only Development probe with isolated short-lived DataTester credentials.

Re-run this command after SSO renewal; no credential file is written.
"""
import argparse
import json
import os
from pathlib import Path
import subprocess
import sys

ACCOUNT = "549509005555"
PROFILE = "improved-train-data-tester"
ROLE_PREFIX = f"arn:aws:sts::{ACCOUNT}:assumed-role/AWSReservedSSO_ImprovedTrain-DataTester_"


def aws(*args):
    return subprocess.run(["aws", "--profile", PROFILE, "--region", "us-east-1", *args],
                          check=True, capture_output=True, text=True).stdout


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("assembly", type=Path, help="Release LolAnalyzer.Api.dll")
    args = parser.parse_args()
    assembly = args.assembly.resolve(strict=True)
    if assembly.name != "LolAnalyzer.Api.dll":
        parser.error("Expected LolAnalyzer.Api.dll")
    identity = json.loads(aws("sts", "get-caller-identity", "--output", "json"))
    arn = identity.get("Arn", "")
    if identity.get("Account") != ACCOUNT or not arn.startswith(ROLE_PREFIX) or "/" not in arn[len(ROLE_PREFIX):]:
        parser.error("STS is not the dedicated DataTester session")
    role = arn.split("/", 2)[1]
    credentials = json.loads(aws("configure", "export-credentials", "--format", "process"))
    if credentials.get("Version") != 1 or not all(credentials.get(name) for name in
        ("AccessKeyId", "SecretAccessKey", "SessionToken", "Expiration")):
        parser.error("DataTester did not export an expiring session")
    # Only the three short-lived session values reach the backend. Bubblewrap hides
    # the host SSO cache; the app has no Riot key and build persistence stays off.
    environment = {key: value for key, value in os.environ.items()
                   if not key.startswith(("AWS_", "RIOT_", "BuildIntelligence__"))}
    environment.update({
        "AWS_ACCESS_KEY_ID": credentials["AccessKeyId"],
        "AWS_SECRET_ACCESS_KEY": credentials["SecretAccessKey"],
        "AWS_SESSION_TOKEN": credentials["SessionToken"],
        "AWS_CONFIG_FILE": "/dev/null", "AWS_SHARED_CREDENTIALS_FILE": "/dev/null",
        "AWS_EC2_METADATA_DISABLED": "true", "ASPNETCORE_ENVIRONMENT": "Development",
        "ASPNETCORE_URLS": "http://127.0.0.1:18083",
        "BuildIntelligence__Api__Enabled": "false",
        "BuildIntelligence__DynamoDb__Enabled": "false",
        "BuildIntelligence__Runtime__ProbeEnabled": "true",
        "BuildIntelligence__Runtime__Mode": "DataTesterTemporary",
        "BuildIntelligence__Runtime__AccountId": ACCOUNT,
        "BuildIntelligence__Runtime__Region": "us-east-1",
        "BuildIntelligence__Runtime__RoleName": role,
    })
    print("DataTester STS verified; starting Development probe on 127.0.0.1:18083", flush=True)
    command = ["bwrap", "--die-with-parent", "--ro-bind", "/", "/",
               "--tmpfs", str(Path.home() / ".aws"), "--tmpfs", "/tmp",
               "--dev-bind", "/dev", "/dev", "--proc", "/proc", "--chdir", str(assembly.parent), "--",
               "dotnet", str(assembly)]
    try:
        return subprocess.run(command, env=environment, check=False).returncode
    except KeyboardInterrupt:
        return 130


if __name__ == "__main__":
    try:
        sys.exit(main())
    except (subprocess.CalledProcessError, ValueError) as error:
        print(f"DataTester startup failed: {type(error).__name__}", file=sys.stderr)
        sys.exit(1)
