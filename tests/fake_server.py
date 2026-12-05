import json, re, sys
from http.server import BaseHTTPRequestHandler, HTTPServer

mode = sys.argv[2]

class H(BaseHTTPRequestHandler):
    def log_message(self, *a): pass

    def send(self, o, code=200):
        b = json.dumps(o).encode()
        self.send_response(code)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(b)))
        self.end_headers()
        self.wfile.write(b)

    def do_POST(self):
        req = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
        if mode == "error":
            return self.send({"error": {"message": "model failed"}}, 400)
        user = req["messages"][-1]["content"]
        b = re.search(r"BEGIN-(\w+)", user)
        e = re.search(r"END-(\w+)", user)
        tokens = max(1, len(user) // 4)
        finish = "stop"
        if mode == "truncated":
            # Keeps only the tail of the prompt, like a window that is too small.
            tokens = 4096
            b = None
        if mode == "lowusage":
            tokens = 1
        if mode == "length":
            finish = "length"
        text = "Window: {} {}\n\n## Verdict\nNo blocking findings.".format(
            b.group(1) if b else "unknown", e.group(1) if e else "unknown")
        self.send({"id": "x", "object": "chat.completion", "created": 1, "model": "fake",
                   "choices": [{"index": 0, "message": {"role": "assistant", "content": text},
                                "finish_reason": finish}],
                   "usage": {"prompt_tokens": tokens, "completion_tokens": 20,
                             "total_tokens": tokens + 20}})

HTTPServer(("127.0.0.1", int(sys.argv[1])), H).serve_forever()
