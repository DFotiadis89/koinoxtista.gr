"""Exercise the published CLI with synthetic communities in a disposable CI stack."""
import hashlib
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
    # Recompute the digest so these exercise domain checks, not just ZIP integrity.
    for field, invalid in [("scheduled", "2026-02-30"), ("minutes", "1.5"), ("title", " ")]:
        bad = json.loads(json.dumps(data))
        row = next(r for r in bad["Catalogs"][0]["Rows"] if r["Table"] == "maintenance")
        row["Values"][field] = invalid
        payload = json.dumps(bad).encode()
        corrupt = root / "invalid.zip"
        with zipfile.ZipFile(corrupt, "w") as z:
            z.writestr("community.json", payload)
            z.writestr("sha256.txt", hashlib.sha256(payload).hexdigest().upper())
        result = subprocess.run(app + ["transfer", "import", str(corrupt), str(identities)],
                                env=env, capture_output=True)
        assert result.returncode != 0 and b"RuleError" in result.stderr, field
    # A conflict after community and access writes must roll back both.
    with sqlite3.connect(target) as db:
        original = db.execute("SELECT definition FROM catalog_versions WHERE version=1").fetchone()[0]
        db.execute("UPDATE catalog_versions SET definition=json_set(definition, '$.Tables[0].Label', 'Conflict')")
    failed = subprocess.run(load, env=env, capture_output=True)
    assert failed.returncode != 0 and b"Conflicting schema version" in failed.stderr
    with sqlite3.connect(target) as db:
        for table in ("communities", "access_index", "catalog_rows"):
            assert db.execute("SELECT count(*) FROM " + table).fetchone() == (0,)
        db.execute("UPDATE catalog_versions SET definition=?", (original,))
    subprocess.run(load, env=env, check=True)
    retry = subprocess.run(load, env=env, capture_output=True)
    assert retry.returncode != 0
    # Simulate the original unversioned SQLite installation with populated tables.
    with sqlite3.connect(target) as db:
        db.execute("DROP INDEX access_by_community")
        db.execute("DROP TABLE koino_schema")
    for _ in range(2):
        subprocess.run(app + ["--migrate"], env=env, check=True)
    with sqlite3.connect(target) as db:
        assert db.execute("SELECT version FROM koino_schema WHERE component='sqlite'").fetchone() == (2,)
        db.execute("UPDATE koino_schema SET version=999")
    assert subprocess.run(app + ["--migrate"], env=env, capture_output=True).returncode != 0
    with sqlite3.connect(target) as db:
        assert db.execute("SELECT version FROM koino_schema").fetchone() == (999,)
        db.execute("UPDATE koino_schema SET version=2")
    # Model concurrent offline edits through independent SQLite connections.
    import concurrent.futures
    def rename(i):
        with sqlite3.connect(target, timeout=15) as db:
            db.execute("UPDATE communities SET state=json_set(state,'$.Name',json_extract(state,'$.Name') || ?) WHERE id=?",
                       (str(i), source))
    with concurrent.futures.ThreadPoolExecutor(4) as pool:
        list(pool.map(rename, range(4)))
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

    # A new database in the disposable service, with the original synthetic identities.
    sql("CREATE DATABASE roundtrip")
    def destination(statement):
        return subprocess.check_output(docker + ["db", "psql", "-U", "postgres", "-d", "roundtrip",
                                                  "-At", "-c", statement], text=True).strip()

    def run_target(*args):
        script = 'export ConnectionStrings__Main="Host=db;Database=roundtrip;Username=postgres;Password=$(cat /run/secrets/db_password)"; exec dotnet Koinoxtista.dll "$@"'
        subprocess.run(docker + ["app", "sh", "-ec", script, "target", *args], check=True)

    run_target("--migrate")
    destination("UPDATE koino_schema SET version=1")
    destination("DROP INDEX catalog_chronology")
    run_target("--migrate")
    assert destination("SELECT count(*) FROM koino_schema WHERE version=2") == "2"
    assert destination("SELECT to_regclass('catalog_chronology')") == "catalog_chronology"
    for i, person in enumerate(mapping):
        destination(f"INSERT INTO accounts VALUES ('{uuid.UUID(person)}','test{i}','fake')")
    for name, content in [("offline.zip", output.read_bytes()),
                          ("reverse.json", json.dumps({v: k for k, v in mapping.items()}).encode())]:
        subprocess.run(docker + ["app", "sh", "-ec", "umask 077; cat > /tmp/" + name],
                       input=content, check=True)
    run_target("transfer", "import", "/tmp/offline.zip", "/tmp/reverse.json")
    run_target("transfer", "export", source, "/tmp/returned.zip")
    result = root / "returned.zip"
    result.write_bytes(subprocess.check_output(docker + ["app", "cat", "/tmp/returned.zip"]))
    with zipfile.ZipFile(result) as z:
        returned = json.loads(z.read("community.json"))
    name = returned["State"]["Name"]
    assert name[:-4] == data["State"]["Name"] and sorted(name[-4:]) == list("0123")
    data["State"]["Name"] = name
    # Membership is a set. PostgreSQL may order same-transaction rows by UUID.
    for bundle in (data, returned):
        for unit in bundle["State"]["Units"]:
            unit["Members"].sort()
        for version in bundle["Catalogs"]:
            version["Rows"].sort(key=lambda row: row["Id"])
    assert returned == data
    assert set(destination("SELECT person FROM access_index").splitlines()) == set(mapping)
    print("Round trip preserved the offline edit, voting history, ledger, links and access")
