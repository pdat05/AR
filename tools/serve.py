"""Máy chủ cục bộ cho bản web AR: HTTPS (bắt buộc để điện thoại mở camera) và HTTP.

Chạy từ thư mục gốc repo:  python tools/serve.py
Điện thoại (cùng Wi-Fi): https://<IP máy tính>:8443/web/
Chứng chỉ tự ký: trình duyệt cảnh báo, chọn Nâng cao → Tiếp tục.
POST /save-mind (chỉ từ máy này) lưu web/cards.mind do web/compile.html tạo.
"""
from __future__ import annotations
import http.server, ipaddress, socket, ssl, subprocess, sys, threading
from functools import partial
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
CERT_DIR = ROOT / ".cert"
HTTPS_PORT, HTTP_PORT = 8443, 8765


def lan_ips():
    ips = set()
    try:
        s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        s.connect(("8.8.8.8", 80)); ips.add(s.getsockname()[0]); s.close()
    except OSError:
        pass
    for info in socket.getaddrinfo(socket.gethostname(), None, socket.AF_INET):
        ips.add(info[4][0])
    return sorted(ip for ip in ips if not ip.startswith(("127.", "169.254.")))


def ensure_cert(ips):
    CERT_DIR.mkdir(exist_ok=True)
    cert, key, stamp = CERT_DIR / "cert.pem", CERT_DIR / "key.pem", CERT_DIR / "ips.txt"
    want = ",".join(ips)
    if cert.exists() and key.exists() and stamp.exists() and stamp.read_text() == want:
        return cert, key
    san = ",".join(["DNS:localhost", "IP:127.0.0.1"] + [f"IP:{ip}" for ip in ips])
    cmd = ["openssl", "req", "-x509", "-newkey", "rsa:2048", "-nodes", "-days", "825",
           "-keyout", str(key), "-out", str(cert), "-subj", "/CN=AR Molecule Builder", "-addext", f"subjectAltName={san}"]
    try:
        subprocess.run(cmd, check=True, capture_output=True)
    except (OSError, subprocess.CalledProcessError):
        cmd[0] = r"C:\Program Files\Git\usr\bin\openssl.exe"
        subprocess.run(cmd, check=True, capture_output=True)
    stamp.write_text(want)
    return cert, key


class Handler(http.server.SimpleHTTPRequestHandler):
    extensions_map = {**http.server.SimpleHTTPRequestHandler.extensions_map,
                      ".js": "text/javascript", ".mjs": "text/javascript",
                      ".mind": "application/octet-stream", ".json": "application/json"}

    def end_headers(self):
        self.send_header("Cache-Control", "no-store")
        super().end_headers()

    def do_POST(self):
        if self.path != "/save-mind" or not ipaddress.ip_address(self.client_address[0]).is_loopback:
            self.send_error(403); return
        data = self.rfile.read(int(self.headers.get("Content-Length", 0)))
        (ROOT / "web" / "cards.mind").write_bytes(data)
        self.send_response(200); self.end_headers(); self.wfile.write(b"ok")
        print(f"Đã lưu web/cards.mind ({len(data)} byte)")

    def log_message(self, *a):
        pass


def main():
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    ips = lan_ips()
    cert, key = ensure_cert(ips)
    handler = partial(Handler, directory=str(ROOT))
    https = http.server.ThreadingHTTPServer(("0.0.0.0", HTTPS_PORT), handler)
    ctx = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
    ctx.load_cert_chain(cert, key)
    https.socket = ctx.wrap_socket(https.socket, server_side=True)
    http_srv = http.server.ThreadingHTTPServer(("0.0.0.0", HTTP_PORT), handler)
    threading.Thread(target=http_srv.serve_forever, daemon=True).start()
    print("Máy chủ AR Molecule Builder")
    for ip in ips:
        print(f"  Điện thoại (camera): https://{ip}:{HTTPS_PORT}/web/")
    print(f"  Máy tính:            http://127.0.0.1:{HTTP_PORT}/web/")
    https.serve_forever()


if __name__ == "__main__":
    main()
