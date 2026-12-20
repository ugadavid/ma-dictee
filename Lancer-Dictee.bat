@echo off
setlocal DisableDelayedExpansion
title Dictee francaise - 127.0.0.1:8000
rem Le code Python est inclus sous la ligne de separation.
py -3 -I -c "import sys,pathlib; p=pathlib.Path(sys.argv[1]); exec(p.read_text(encoding='utf-8').rsplit('# --- Python ---',1)[1])" "%~f0"
if errorlevel 1 pause
exit /b

# --- Python ---
import os
import subprocess
from http.client import HTTPConnection, HTTPException
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

page = Path(sys.argv[1]).with_name("dictee-v13.html")
host, port = "127.0.0.1", 8000
route = "/" + page.name
url = f"http://{host}:{port}{route}"

def open_chrome():
    for key in ("ProgramFiles", "ProgramFiles(x86)", "LOCALAPPDATA"):
        if key in os.environ:
            chrome = Path(os.environ[key]) / "Google/Chrome/Application/chrome.exe"
            if chrome.is_file():
                subprocess.Popen([str(chrome), url])
                return
    try:
        os.startfile("chrome.exe", arguments=url)
    except OSError:
        sys.exit("Chrome introuvable. Verifiez son installation.")

def already_served():
    conn = HTTPConnection(host, port, timeout=2)
    try:
        conn.request("GET", route)
        response = conn.getresponse()
        data = page.read_bytes()
        return response.status == 200 and response.read(len(data)+1) == data
    except (OSError, HTTPException):
        return False
    finally:
        conn.close()

class DictationPage(BaseHTTPRequestHandler):
    def do_GET(self):
        if self.path.split("?", 1)[0] != route:
            self.send_error(404)
            return
        try:
            data = page.read_bytes()
        except OSError:
            self.send_error(404)
            return
        self.send_response(200)
        self.send_header("Content-Type", "text/html; charset=utf-8")
        self.send_header("Content-Length", str(len(data)))
        self.send_header("Cache-Control", "no-store")
        self.end_headers()
        self.wfile.write(data)

    def log_message(self, *args):
        pass

if not page.is_file():
    sys.exit("Placez ce lanceur dans le meme dossier que " + page.name)

ThreadingHTTPServer.allow_reuse_address = False
try:
    server = ThreadingHTTPServer((host, port), DictationPage)
except OSError as error:
    if already_served():
        open_chrome()
        sys.exit(0)
    sys.exit(f"Port {port} indisponible. Verifiez le serveur existant. {error}")

with server:
    print("Dictee francaise ouverte sur " + url, flush=True)
    print("Ctrl+C pour arreter le serveur.", flush=True)
    open_chrome()
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        pass
