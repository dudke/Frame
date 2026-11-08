#!/usr/bin/env python3
"""Free MyMemory adapter for the existing LibreTranslate-compatible news client."""
import json
import os
import sys
import urllib.error
import urllib.parse
import urllib.request
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from functools import lru_cache

@lru_cache(maxsize=2048)
def translate(text):
    parts = []
    while text:
        chunk = text[:300]
        while len(chunk.encode('utf-8')) > 500:
            chunk = chunk[:-1]
        if len(text) > len(chunk) and ' ' in chunk:
            chunk = chunk[:chunk.rfind(' ') + 1]
        parts.append(chunk)
        text = text[len(chunk):]
    output = []
    for part in parts:
        query = urllib.parse.urlencode({'q': part, 'langpair': 'en|zh-CN'})
        req = urllib.request.Request('https://api.mymemory.translated.net/get?' + query, headers={'User-Agent': 'Frame-News-Translation/1.0'})
        with urllib.request.urlopen(req, timeout=8) as response:
            data = json.load(response)
        if data.get('responseStatus') != 200 or data.get('quotaFinished'):
            raise ValueError('Translation service unavailable or daily free quota reached')
        result = data.get('responseData', {}).get('translatedText')
        if not isinstance(result, str) or not result.strip():
            raise ValueError('Empty translation')
        output.append(result.strip())
    return ' '.join(output)

class Handler(BaseHTTPRequestHandler):
    def respond(self, status, body):
        data = json.dumps(body, ensure_ascii=False).encode('utf-8')
        if status != 200: print('translation adapter status:', status, file=sys.stderr, flush=True)
        self.send_response(status)
        self.send_header('Content-Type', 'application/json; charset=utf-8')
        self.send_header('Content-Length', str(len(data)))
        self.end_headers()
        self.wfile.write(data)
    def do_GET(self):
        if self.path == '/health': self.respond(200, {'status': 'ok'})
        else: self.respond(404, {'error': 'not found'})
    def do_POST(self):
        if self.path != '/translate': return self.respond(404, {'error': 'not found'})
        try:
            if self.headers.get('Transfer-Encoding', '').lower() == 'chunked':
                chunks, size = [], 0
                while True:
                    line = self.rfile.readline(128)
                    if not line: raise ValueError('incomplete chunk')
                    length = int(line.split(b';', 1)[0].strip(), 16)
                    if length == 0:
                        while self.rfile.readline(1024) not in (b'\r\n', b'\n', b''): pass
                        break
                    size += length
                    if size > 8192: raise ValueError('request too large')
                    chunk = self.rfile.read(length)
                    if len(chunk) != length or self.rfile.read(2) != b'\r\n': raise ValueError('invalid chunk')
                    chunks.append(chunk)
                raw = b''.join(chunks)
            else:
                length = int(self.headers.get('Content-Length', '0'))
                if length <= 0 or length > 8192: return self.respond(400, {'error': 'invalid request'})
                raw = self.rfile.read(length)
            body = json.loads(raw)
            text = body.get('q')
            if not isinstance(text, str) or not text.strip() or len(text) > 1000 or body.get('source') != 'en' or body.get('target') != 'zh':
                return self.respond(400, {'error': 'invalid request'})
            self.respond(200, {'translatedText': translate(text)})
        except (ValueError, OSError, urllib.error.URLError, json.JSONDecodeError):
            self.respond(503, {'error': 'free translation temporarily unavailable'})
    def log_message(self, format, *args):
        pass

if __name__ == '__main__':
    ThreadingHTTPServer((os.environ.get('FRAME_TRANSLATION_BIND', '127.0.0.1'), 5000), Handler).serve_forever()
