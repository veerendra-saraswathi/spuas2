"""SPUAS2 local Unity process monitor. Run from the repository root."""
import argparse
import csv
import json
import threading
import time
import webbrowser
from datetime import datetime, timezone
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import urlsplit

from tools.resource_monitor import read_process

PAGE = Path(__file__).with_name("live_dashboard.html")


class Monitor:
    def __init__(self, pid, folder, reader=read_process):
        self.pid, self.folder, self.reader = pid, folder, reader
        folder.mkdir(parents=True, exist_ok=True)
        self.lock = threading.Lock()
        self.file = None
        self.name = self.error = ""
        self.rows = []

    def start(self):
        with self.lock:
            if self.file:
                return
            stamp = datetime.now(timezone.utc).strftime("%Y%m%d-%H%M%S-%f")
            name = f"unity-monitor-{stamp}.jsonl"
            self.file = (self.folder / name).open("x", encoding="utf8")
            self.name, self.rows, self.error = name, [], ""
            self.begin = time.monotonic()
            self.sample()

    def sample(self):
        if not self.file:
            return
        try:
            values = self.reader(self.pid)
            row = dict(pid=self.pid, timestamp=datetime.now(timezone.utc).isoformat(),
                       elapsed_s=round(time.monotonic() - self.begin, 3), **values)
            self.file.write(json.dumps(row, allow_nan=False) + "\n")
            self.file.flush()
            self.rows = self.rows[-119:] + [row]
        except (OSError, ValueError) as exc:
            self.error = str(exc)
            self.close()

    def close(self):
        if self.file:
            self.file.close()
            self.file = None

    def stop(self):
        with self.lock:
            self.close()

    def run(self, done):
        while not done.wait(1):
            with self.lock:
                self.sample()

    def snapshot(self):
        with self.lock:
            names = sorted((p.name for p in self.folder.glob("unity-monitor-*.jsonl")
                            if p.is_file() and not p.is_symlink()), reverse=True)
            path = self.folder / "benchmark-summary.csv"
            benchmarks = []
            if path.is_file():
                with path.open(newline="", encoding="utf8") as f:
                    benchmarks = list(csv.DictReader(f))
            return dict(pid=self.pid, active=bool(self.file), name=self.name,
                        rows=self.rows, error=self.error, history=names, benchmarks=benchmarks)

    def replay(self, name):
        path = self.folder / name
        if (Path(name).name != name or not path.match("unity-monitor-*.jsonl")
                or path.is_symlink() or not path.is_file()):
            raise ValueError("Unknown recording")
        with self.lock, path.open(encoding="utf8") as f:
            return [json.loads(line) for line in f if line.strip()]


class Handler(BaseHTTPRequestHandler):
    def log_message(self, *args):
        pass

    def reply(self, data, html=False):
        body = data if html else json.dumps(data, allow_nan=False).encode()
        self.send_response(200)
        self.send_header("Content-Type", ("text/html" if html else "application/json") + "; charset=utf-8")
        self.send_header("Cache-Control", "no-store")
        self.send_header("X-Frame-Options", "DENY")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def handle_request(self, post):
        host = "127.0.0.1:" + str(self.server.server_port)
        if self.headers.get("Host") != host or (post and (
                self.headers.get("Origin") != "http://" + host or
                self.headers.get("X-SPUAS") != "1")):
            return self.send_error(403)
        m = self.server.monitor
        route = urlsplit(self.path).path
        try:
            if post:
                if route not in ("/start", "/stop"):
                    return self.send_error(404)
                (m.start if route == "/start" else m.stop)()
            elif route == "/":
                return self.reply(PAGE.read_bytes(), True)
            elif route.startswith("/history/"):
                return self.reply(m.replay(route[9:]))
            elif route != "/state":
                return self.send_error(404)
            self.reply(m.snapshot())
        except (OSError, ValueError, csv.Error):
            self.send_error(400, "Cannot read or write recording")

    def do_GET(self):
        self.handle_request(False)

    def do_POST(self):
        self.handle_request(True)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--pid", type=int, required=True)
    parser.add_argument("--port", type=int, default=8765)
    args = parser.parse_args()
    if args.pid <= 0:
        parser.error("PID must be positive")
    monitor = Monitor(args.pid, Path("results/unity"))
    done = threading.Event()
    with ThreadingHTTPServer(("127.0.0.1", args.port), Handler) as server:
        server.monitor = monitor
        threading.Thread(target=monitor.run, args=(done,), daemon=True).start()
        url = f"http://127.0.0.1:{server.server_port}/"
        print(url, flush=True)
        webbrowser.open(url)
        try:
            server.serve_forever()
        except KeyboardInterrupt:
            pass
        finally:
            done.set()
            monitor.stop()


if __name__ == "__main__":
    main()
