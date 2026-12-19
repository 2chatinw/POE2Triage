# Preview the pages taken out of Poe2Triage-v1.4.exe without running the exe.
# Stands in for the exe's built-in settings server (127.0.0.1, /api/weights, /api/lang, /api/items).
import http.server, os, sys
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
PAGES = {'/': 'extracted/settings-page.html', '/overlay': 'mockups/overlay.html'}
class H(http.server.BaseHTTPRequestHandler):
    def send(self, code, ctype, body):
        b = body.encode('utf-8') if isinstance(body, str) else body
        self.send_response(code); self.send_header('Content-Type', ctype); self.send_header('Content-Length', str(len(b)))
        self.send_header('Cache-Control', 'no-store'); self.end_headers(); self.wfile.write(b)
    def do_GET(self):
        p = self.path.split('?')[0]
        if p in PAGES:
            with open(os.path.join(ROOT, PAGES[p]), 'rb') as f: return self.send(200, 'text/html; charset=utf-8', f.read())
        if p == '/api/weights': return self.send(200, 'application/json', 'null')
        if p == '/api/lang': return self.send(200, 'text/plain', 'th')
        if p == '/api/items': return self.send(200, 'text/plain; charset=utf-8', '')
        self.send(404, 'text/plain', 'not found')
    def do_POST(self):
        self.rfile.read(int(self.headers.get('content-length') or 0)); self.send(200, 'text/plain', 'ok')
    def log_message(self, *a): pass
port = int(sys.argv[1]) if len(sys.argv) > 1 else 47812
http.server.ThreadingHTTPServer(('127.0.0.1', port), H).serve_forever()
