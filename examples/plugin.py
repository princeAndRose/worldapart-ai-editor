"""WorldApart plugin API 1 example. Run with Python 3 and stop with Ctrl+C."""
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import json


class Handler(BaseHTTPRequestHandler):
    def do_POST(self):
        if (self.path != "/worldapart/v1" or "Origin" in self.headers
                or self.headers.get("Host") != "127.0.0.1:18992"):
            return self.send_error(403)
        try:
            self.connection.settimeout(3)
            n = int(self.headers["Content-Length"])
            if not 0 < n <= 2097152:
                return self.send_error(413)
            data = json.loads(self.rfile.read(n))
            if data["api"] != 1 or data["id"] != "example.ink":
                return self.send_error(400)
            payload = data["payload"]
            if data["hook"] == "edit-text":
                result = {"text": "\n".join(s.rstrip() for s in payload["text"].splitlines())}
            elif data["hook"] == "before-send":
                user = next((m["content"] for m in reversed(payload["messages"])
                             if m["role"] == "user"), "")
                result = {"system": "描写雨声时留意人物的心情。" if "雨" in user else ""}
            else:
                return self.send_error(400)
        except (KeyError, ValueError, TypeError, AttributeError, TimeoutError):
            return self.send_error(400)
        body = json.dumps(result, ensure_ascii=False).encode("utf-8")
        self.send_response(200)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def log_message(self, *args):
        pass


if __name__ == "__main__":
    with ThreadingHTTPServer(("127.0.0.1", 18992), Handler) as http:
        try:
            http.serve_forever()
        except KeyboardInterrupt:
            pass
