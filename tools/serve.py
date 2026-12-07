#!/usr/bin/env python3
"""
Serve a Unity WebGL build locally, with the headers a Brotli build needs.

    tools/serve.py                       Builds/web on http://127.0.0.1:8065
    tools/serve.py Builds/web --port 8080
    tools/serve.py --host 0.0.0.0 --plain   to a phone on the same Wi-Fi (PLAN §12.105)

The build ships Brotli-compressed with no decompression fallback (PLAN §6), so
the server must say so: every `*.br` file goes out with `Content-Encoding: br`
and the content type of what is inside it (`.wasm.br` is application/wasm,
which is also what lets the browser compile it while it streams). A server that
sends these as plain octet-streams gets a loader error, not a slow load.

Local only: it binds 127.0.0.1 unless --host says otherwise. --host 0.0.0.0
lets a phone on the same network open http://<the Mac's address>:8065/; only
for as long as the test, since anyone on that network can then fetch the build
(licensed sounds included). A browser decodes Brotli only over https or from
localhost, so a phone at a plain http address is sent the files decoded:
--plain does that (it needs Python's brotli: pip3 install brotli). Android's
Chrome can instead reach the Mac's localhost over USB (adb reverse tcp:8065
tcp:8065), and then needs neither. Stop it with Ctrl-C (or kill the process) —
nothing here should be left running.
"""
import argparse
import functools
import http.server
import os
import sys

TYPES = {
    ".wasm": "application/wasm",
    ".js": "application/javascript",
    ".data": "application/octet-stream",
    ".json": "application/json",
    ".symbols.json": "application/json",
}


class Handler(http.server.SimpleHTTPRequestHandler):
    plain = False

    def send_head(self):
        # --plain: a .br file sent as what it holds, decoded here (the phone's browser will not, over plain http).
        path = self.translate_path(self.path)
        if not (self.plain and path.endswith(".br") and os.path.isfile(path)):
            return super().send_head()
        import brotli, io
        with open(path, "rb") as f:
            body = brotli.decompress(f.read())
        self.send_response(200)
        self.send_header("Content-Type", self.guess_type(path))
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        return io.BytesIO(body)

    def end_headers(self):
        # The content type comes from guess_type below; this adds the encoding.
        if self.translate_path(self.path).endswith(".br") and not self.plain:
            self.send_header("Content-Encoding", "br")
        self.send_header("Cache-Control", "no-cache")
        super().end_headers()

    def guess_type(self, path):
        if path.endswith(".br"):
            inner = path[:-3]
            for e in sorted(TYPES, key=len, reverse=True):
                if inner.endswith(e):
                    return TYPES[e]
            return "application/octet-stream"
        if path.endswith(".wasm"):
            return "application/wasm"
        return super().guess_type(path)

    def log_message(self, fmt, *args):
        sys.stderr.write("  %s\n" % (fmt % args))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("dir", nargs="?", default="Builds/web")
    ap.add_argument("--port", type=int, default=8065)
    ap.add_argument("--host", default="127.0.0.1", help="0.0.0.0 to reach it from a phone on the same network")
    ap.add_argument("--plain", action="store_true", help="send .br files decoded (a phone over plain http)")
    a = ap.parse_args()
    if a.plain:
        try:
            import brotli  # noqa: F401
        except ImportError:
            sys.exit("serve.py: --plain needs Python's brotli (pip3 install brotli)")
        Handler.plain = True
    if not os.path.isfile(os.path.join(a.dir, "index.html")):
        sys.exit(f"serve.py: no index.html in {a.dir} — build first (tools/unity.sh -nographics -executeMethod LanesOfVietnam.Tools.Build.WebGL)")
    handler = functools.partial(Handler, directory=a.dir)
    # (A listen queue of 5, Python's own, drops connections when the game asks for its sounds all at once.)
    http.server.ThreadingHTTPServer.request_queue_size = 128
    httpd = http.server.ThreadingHTTPServer((a.host, a.port), handler)
    where = a.host
    if a.host == "0.0.0.0":
        import socket
        try:
            s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM); s.connect(("10.255.255.255", 1)); where = s.getsockname()[0]; s.close()
        except OSError:
            where = "<this machine's address>"
    print(f"serving {a.dir} on http://{where}:{a.port}/{'  (decoded)' if a.plain else ''}  (Ctrl-C to stop)", flush=True)
    try:
        httpd.serve_forever()
    except KeyboardInterrupt:
        pass


if __name__ == "__main__":
    main()
