#!/usr/bin/env python3
"""
Мини-сервер для конструктора уровней.

Запуск из корня репозитория:
    python3 Tools/LevelEditor/serve.py            # http://localhost:8765
    python3 Tools/LevelEditor/serve.py 9000       # свой порт
    HOST=0.0.0.0 python3 Tools/LevelEditor/serve.py

Что умеет:
  * отдаёт любые файлы репозитория (сам редактор лежит в Tools/LevelEditor/index.html);
  * POST /api/save-levels  — сохраняет присланный текст пака в Assets/Resources/Levels.txt
    (старая версия сохраняется рядом как Levels.txt.bak);
  * POST /api/validate     — проверяет присланный текст тем же парсером, что и движок
    (формат блока, размер 120x180, наличие B, воды, комнаты, не более 3 уточек).

Зависимостей нет — только стандартная библиотека Python 3.
"""
import json
import os
import sys
import urllib.parse
from http.server import ThreadingHTTPServer, SimpleHTTPRequestHandler

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
LEVELS = os.path.join(ROOT, "Assets", "Resources", "Levels.txt")
EDITOR = "/Tools/LevelEditor/index.html"

ALLOWED = set("#R .wpbBSD P*O")
VALID_CHARS = set("#R .wpbBSDSP*O")


def parse_pack(text):
    """Повторяет LevelParser.ParsePack из движка (Assets/Scripts/Core/Levels.cs)."""
    levels = []
    problems = []
    cur = None
    for raw in text.replace("\r", "").split("\n"):
        line = raw
        if cur is not None and cur["in_map"]:
            t = line.strip()
            if t.startswith("[") and t.endswith("]") and len(t) > 1:
                cur["in_map"] = False
            else:
                cur["rows"].append(line)
                continue
        t = line.strip()
        if not t:
            continue
        if t[0] in "#;":
            continue
        if t[0] == "[" and t[-1] == "]":
            if cur is not None:
                levels.append(cur)
            cid = t[1:-1].strip() or ("level_%d" % (len(levels) + 1))
            cur = {"id": cid, "name": "", "hint": "", "need": 20.0, "start": 0.0, "par": 0.0,
                   "budget": 0.0, "poison": 0.0, "rows": [], "in_map": False}
            continue
        if cur is None or ":" not in t:
            continue
        key, val = t.split(":", 1)
        key = key.strip().lower()
        val = val.strip()
        if key in ("name", "hint"):
            cur[key] = val
        elif key in ("need", "start", "par", "budget", "poison"):
            try:
                cur[key] = float(val.replace(",", "."))
            except ValueError:
                pass
        elif key == "map":
            cur["in_map"] = True
    if cur is not None:
        levels.append(cur)

    out = []
    for lv in levels:
        rows = []
        width = 0
        raw_rows = lv["rows"]
        for i, line in enumerate(raw_rows):
            ln = line.replace("\r", "").rstrip(" \t")
            if len(ln) == 0 and i == len(raw_rows) - 1:
                continue
            width = max(width, len(ln))
            rows.append(ln)
        rows = [r.ljust(width, " ") for r in rows]
        lv["rows"] = rows
        lv["width"] = width
        lv["height"] = len(rows)
        out.append(lv)
        # validation mirrors LevelParser.Validate
        probs = []
        if width <= 0 or len(rows) <= 0:
            probs.append("Уровень пуст")
        faucets = rooms = water = ducks = sources = 0
        for y, row in enumerate(rows):
            for x, ch in enumerate(row):
                if ch not in VALID_CHARS:
                    probs.append("Неизвестный символ '%s' в (%d,%d)" % (ch, x, y))
                if ch == "B":
                    faucets += 1
                elif ch == "b":
                    rooms += 1
                elif ch == "w":
                    water += 1
                elif ch == "S":
                    sources += 1
                elif ch == "*":
                    ducks += 1
        if faucets == 0:
            probs.append("Нет жёлоба-приёмника (B)")
        if water == 0 and sources == 0:
            probs.append("Нет воды (w или S)")
        if lv["need"] <= 0:
            probs.append("need должно быть больше нуля")
        if ducks > 3:
            probs.append("Уточек больше трёх (%d)" % ducks)
        if rooms == 0:
            probs.append("Нет комнаты с ванной (b)")
        if width != 120 or len(rows) != 180:
            probs.append("Размер карты %dx%d (ожидается 120x180 клеток)" % (width, len(rows)))
        lv["problems"] = probs
        for p in probs:
            problems.append(lv["id"] + ": " + p)
    return out, problems


class Handler(SimpleHTTPRequestHandler):
    def __init__(self, *a, **kw):
        super().__init__(*a, directory=ROOT, **kw)

    def log_message(self, fmt, *args):
        sys.stderr.write("[editor] " + (fmt % args) + "\n")

    def do_GET(self):
        if self.path in ("/", "/editor", "/editor/"):
            self.send_response(302)
            self.send_header("Location", EDITOR)
            self.end_headers()
            return
        if self.path.startswith("/Assets/Resources/Levels.txt"):
            # never cache the level pack: the editor reloads it on every refresh
            self.send_response(200)
            self.send_header("Content-Type", "text/plain; charset=utf-8")
            self.send_header("Cache-Control", "no-store")
            try:
                with open(LEVELS, "rb") as f:
                    data = f.read()
            except OSError:
                data = b""
            self.send_header("Content-Length", str(len(data)))
            self.end_headers()
            self.wfile.write(data)
            return
        if self.path.startswith("/api/ping"):
            self._json({"ok": True, "root": ROOT})
            return
        super().do_GET()

    def _read_body(self):
        n = int(self.headers.get("Content-Length", "0") or "0")
        return self.rfile.read(n).decode("utf-8", "replace") if n > 0 else ""

    def _json(self, obj, code=200):
        data = json.dumps(obj, ensure_ascii=False).encode("utf-8")
        self.send_response(code)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)

    def do_POST(self):
        path = urllib.parse.urlparse(self.path).path
        if path == "/api/save-levels":
            text = self._read_body()
            if "[level_" not in text:
                self._json({"ok": False, "error": "Это не похоже на пак уровней ([level_01] ...)"}, 400)
                return
            levels, problems = parse_pack(text)
            try:
                if os.path.exists(LEVELS):
                    with open(LEVELS, "rb") as f:
                        old = f.read()
                    with open(LEVELS + ".bak", "wb") as f:
                        f.write(old)
                with open(LEVELS, "w", encoding="utf-8", newline="\n") as f:
                    f.write(text)
            except OSError as e:
                self._json({"ok": False, "error": "Не удалось записать файл: %s" % e}, 500)
                return
            self._json({"ok": True, "levels": len(levels), "problems": problems})
            return
        if path == "/api/validate":
            text = self._read_body()
            levels, problems = parse_pack(text)
            self._json({"ok": True, "levels": len(levels), "problems": problems})
            return
        self._json({"ok": False, "error": "unknown endpoint"}, 404)


def main():
    port = 8765
    if len(sys.argv) > 1:
        try:
            port = int(sys.argv[1])
        except ValueError:
            pass
    host = os.environ.get("HOST", "0.0.0.0")
    srv = ThreadingHTTPServer((host, port), Handler)
    print("Конструктор уровней:  http://localhost:%d%s" % (port, EDITOR))
    print("Редактируется файл:   %s" % LEVELS)
    print("Ctrl+C — остановить.")
    try:
        srv.serve_forever()
    except KeyboardInterrupt:
        pass


if __name__ == "__main__":
    main()
