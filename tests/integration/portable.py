"""Run only against a fresh self-contained package on a disposable runner."""
import concurrent.futures
import http.cookiejar
import json
import os
import pathlib
import sqlite3
import subprocess
import urllib.error
import sys
import tempfile
import time
import urllib.request
import uuid

binary = pathlib.Path(sys.argv[1]).resolve()
base = "http://127.0.0.1:5080"
client = urllib.request.build_opener(urllib.request.ProxyHandler({}),
                                     urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
credentials = {"login": str(uuid.uuid4()), "password": str(uuid.uuid4())}

def api(path, body=None):
    request = urllib.request.Request(base + path, None if body is None else json.dumps(body).encode(),
                                     {"Content-Type": "application/json", "X-Koinoxtista": "1"})
    with client.open(request, timeout=15) as response:
        return json.loads(response.read() or b"null")

with tempfile.TemporaryDirectory() as folder:
    data = pathlib.Path(folder) / "offline data"
    env = dict(os.environ, KOINO_PORTABLE_DIR=str(data))
    for first in (True, False):
        server = subprocess.Popen([binary, "--portable"], env=env, cwd=folder)
        try:
            for attempt in range(100):
                if server.poll() is not None:
                    raise RuntimeError("Package exited at startup")
                try:
                    api("/ready")
                    break
                except OSError:
                    time.sleep(.2)
            else:
                raise TimeoutError("Package did not start")
            api("/health/catalog")
            with client.open(base + "/", timeout=10) as page:
                assert b"<html" in page.read().lower()
            if first:
                # Simulate an unavailable catalog without touching the core tables.
                with sqlite3.connect(data / "community.db") as db:
                    db.execute("ALTER TABLE catalog_rows RENAME TO unavailable")
                    try:
                        api("/health/catalog")
                    except urllib.error.HTTPError as error:
                        assert error.code == 503
                    else:
                        raise AssertionError("Catalog probe failed to detect a storage outage")
                    api("/ready")
                    db.execute("ALTER TABLE unavailable RENAME TO catalog_rows")
                db.close()
                api("/health/catalog")
                api("/api/register", credentials)
            api("/api/login", credentials)
            if first:
                group = api("/api/communities/", {"action":"create", "name":"Offline"})
                path = "/api/communities/" + group["id"]
                def add(i):
                    api(path, {"action":"unit", "name":str(i), "shares":100})
                with concurrent.futures.ThreadPoolExecutor(4) as pool:
                    list(pool.map(add, range(4)))
            assert {u["name"] for u in api(path)["units"]} == {"0", "1", "2", "3"}
            assert (data / "community.db").is_file()
        finally:
            server.kill()
            server.wait(timeout=15)
    print("Portable frontend, concurrent writes and restart passed")
