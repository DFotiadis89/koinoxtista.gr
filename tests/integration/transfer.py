"""Exercise the published CLI with synthetic communities in a disposable CI stack."""
import json
import os
import pathlib
import sqlite3
import subprocess
import tempfile
import uuid
import zipfile

app = ["dotnet", "backend/bin/Debug/net10.0/Koinoxtista.dll"]
docker = ["docker", "compose", "-f", "infrastructure/self-hosted/compose.yaml", "exec", "-T"]
def sql(statement):
    return subprocess.check_output(docker + ["db", "psql", "-U", "postgres", "-d", "koinoxtista",
                                              "-At", "-c", statement], text=True).strip()

source = str(uuid.UUID(sql("select community from catalog_rows limit 1")))
# Read the secret only inside the disposable app container.
export = 'export ConnectionStrings__Main="Host=db;Database=koinoxtista;Username=postgres;Password=$(cat /run/secrets/db_password)"; exec dotnet Koinoxtista.dll transfer export "$1" /tmp/test.koinoxtista.zip'
subprocess.run(docker + ["app", "sh", "-ec", export, "export", source], check=True)

with tempfile.TemporaryDirectory() as folder:
    root = pathlib.Path(folder)
    archive = root / "in.zip"
    archive.write_bytes(subprocess.check_output(docker + ["app", "cat", "/tmp/test.koinoxtista.zip"]))
    with zipfile.ZipFile(archive) as z:
        data = json.loads(z.read("community.json"))
    assert not data["State"]["Invites"]
    mapping = {p: str(uuid.uuid4()) for p in data["People"]}
    identities = root / "map.json"
    identities.write_text(json.dumps(mapping))
    target = root / "destination.db"
    env = dict(os.environ, Storage__Provider="SQLite", ConnectionStrings__Main="Data Source=" + str(target))
    subprocess.run(app + ["--migrate"], env=env, check=True)
    with sqlite3.connect(target) as db:
        for i, person in enumerate(mapping.values()):
            db.execute("INSERT INTO accounts VALUES (?,?,?)", (person, str(i), "test-only"))
    load = app + ["transfer", "import", str(archive), str(identities)]
    subprocess.run(load, env=env, check=True)
    retry = subprocess.run(load, env=env, capture_output=True)
    assert retry.returncode != 0
    output = root / "out.zip"
    subprocess.run(app + ["transfer", "export", source, str(output)], env=env, check=True)
    with zipfile.ZipFile(output) as z:
        restored = json.loads(z.read("community.json"))
    assert restored["Id"] == source and restored["State"]["Owner"] == mapping[data["State"]["Owner"]]
    assert set(restored["People"]) == set(mapping.values())
    assert restored["State"]["Entries"] == data["State"]["Entries"]
    assert restored["Catalogs"] == data["Catalogs"] and len(restored["Catalogs"][0]["Rows"]) == 2
    assert len(restored["State"]["Proposals"]) == 2
    print("PostgreSQL to SQLite transfer, identity rebinding, links, balances and collision protection passed")
