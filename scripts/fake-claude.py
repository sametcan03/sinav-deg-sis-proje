#!/usr/bin/env python3
"""
Test için sahte Claude Messages API ve Gemini generateContent sunucusu (gerçek API anahtarı gerektirmez).

Kullanım: python3 scripts/fake-claude.py <port> <istek-kayit-dosyasi>
API'yi şu ayarlarla başlatın:
  Ai__Provider=Claude Ai__Claude__ApiKey=test Ai__Claude__BaseUrl=http://localhost:<port>
  ya da Ai__Provider=Gemini Ai__Gemini__ApiKey=test Ai__Gemini__BaseUrl=http://localhost:<port>

- Soru–kazanım eşleştirme isteğinde: i. soru -> ÖÇ((i-1) mod k + 1), konu "Konu i".
- Rapor yorumu isteğinde: sabit bir Türkçe yorum döner.
Her istek gövdesi kayıt dosyasına bir satır JSON olarak eklenir (testler buradan doğrular).
"""
import json
import re
import sys
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

PORT, LOG = int(sys.argv[1]), sys.argv[2]


def user_text(body):
    content = body["messages"][0]["content"]
    if isinstance(content, str):
        return content
    return "\n".join(b.get("text", "") for b in content if b.get("type") == "text")


def mapping_answer(text):
    count = int(re.search(r"soru sayısı: (\d+)", text).group(1))
    codes = re.findall(r"^- (ÖÇ\d+):", text, re.M)
    questions = []
    for i in range(1, count + 1):
        code = codes[(i - 1) % len(codes)]
        outcomes = [{"code": code, "confidence": 0.9, "role": "primary",
                     "rationale": f"Soru {i}, {code} kazanımını ölçüyor."}]
        # 1. soru iki çıktıyı ölçer: ikincilin güveni daha yüksek — birincili güven değil rol belirlemeli (4.2).
        # Yalnızca adı "çok çıktılı" içeren sınavlarda; diğer betiklerin rapor beklentileri değişmesin.
        if i == 1 and len(codes) > 1 and "çok çıktılı" in text:
            outcomes.append({"code": codes[1], "confidence": 0.95, "role": "secondary",
                             "rationale": f"Soru 1, {codes[1]} kazanımını ikincil olarak ölçüyor."})
        questions.append({"number": i, "text": f"Soru {i} metni", "topic": f"Konu {i}", "outcomes": outcomes})
    return json.dumps({"questions": questions}, ensure_ascii=False)


def key_answer(text):
    # Cevap anahtarı ayrıştırma: i. sorunun cevabı "ABCDE"[(i-1) mod 5]; 2. soru bilerek yanlış ("Z"),
    # 3. soru okunamadı (boş) — öğretim elemanının düzeltmesi sınanır.
    count = int(re.search(r"çoktan seçmeli soru sayısı: (\d+)", text).group(1))
    questions = []
    for i in range(1, count + 1):
        answer = "Z" if i == 2 else "" if i == 3 else "ABCDE"[(i - 1) % 5]
        questions.append({"number": i, "text": f"Soru {i} kökü" + (" $x^2 + 1$" if i == 1 else ""),
                          "options": ["a", "b", "c", "d", "e"], "answer": answer, "points": 0,
                          "media": ["Denklem"] if i == 1 else []})
    # Kağıtta olmayan (uydurulmuş) bir soru: sistem bunu almamalı ve bildirmeli.
    questions.append({"number": count + 1, "text": "Uydurma soru", "options": [], "answer": "A", "points": 0, "media": []})
    return json.dumps({"questions": questions}, ensure_ascii=False)


def analysis_answer(text):
    # Öneriler istatistiklerden: en zayıf çıktı için doğru oranla bir öneri (tutarlı) ve bilerek yanlış oranla
    # bir öneri (tutarsız) — sistemin doğrulaması sınanır.
    suggestions = []
    m = re.search(r"<istatistikler>\s*(\{.*\})\s*</istatistikler>", text, re.S)
    if m:
        stats = json.loads(m.group(1))
        measured = [o for o in stats.get("outcomes", []) if o.get("successRate") is not None and o.get("questionNumbers")]
        if measured:
            weak = min(measured, key=lambda o: o["successRate"])
            suggestions.append({"action": f"{weak['code']} konuları tekrar edilmeli.", "rationale": f"{weak['code']} başarısı %{weak['successRate']}.",
                                "outcomeCode": weak["code"], "questionNumbers": weak["questionNumbers"][:2], "rateKind": "outcomeSuccess",
                                "citedRate": weak["successRate"], "option": "", "topic": ""})
            suggestions.append({"action": f"{weak['code']} için ek ödev verilmeli.", "rationale": "Başarı düşük.",
                                "outcomeCode": weak["code"], "questionNumbers": weak["questionNumbers"][:1], "rateKind": "outcomeSuccess",
                                "citedRate": weak["successRate"] + 20, "option": "", "topic": ""})
            # 6.1 Yönerge örneği: aynı yanlış şıkkı işaretleyen öğrenci oranı yüksek soru (oran türü wrongOption).
            wrong = [q for q in stats.get("questions", []) if not q.get("canceled") and q.get("mostCommonWrongOption")]
            if wrong:
                q = max(wrong, key=lambda q: q["mostCommonWrongRate"])
                suggestions.append({"action": f"{q['number']}. sorudaki {q['mostCommonWrongOption']} çeldiricisi derste ele alınmalı.",
                                    "rationale": f"Öğrencilerin %{q['mostCommonWrongRate']}'i {q['mostCommonWrongOption']} şıkkını seçti.",
                                    "outcomeCode": (q.get("outcomeCodes") or [""])[0], "questionNumbers": [q["number"]],
                                    "rateKind": "wrongOption", "citedRate": q["mostCommonWrongRate"],
                                    "option": q["mostCommonWrongOption"], "topic": ""})
            # Gerekçesi eksik öneri (soru ve oran yok): sistem işaretlemeli.
            suggestions.append({"action": "Genel tekrar yapılmalı.", "rationale": "", "outcomeCode": weak["code"],
                                "questionNumbers": [], "rateKind": "outcomeSuccess", "citedRate": None, "option": "", "topic": ""})
    return json.dumps({
        "summary": "Sınav genelinde başarı orta düzeyde.",
        "findings": [{"title": "ÖÇ2 eksik", "detail": "Öğrencilerin çoğu ÖÇ2 sorularını yanlış yapmış.",
                      "outcomeCodes": ["ÖÇ2"], "questionNumbers": [2]}],
        "recommendations": ["ÖÇ2 konuları tekrar edilmeli."],
        "suggestions": suggestions,
    }, ensure_ascii=False)


class Handler(BaseHTTPRequestHandler):
    def do_POST(self):
        body = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
        with open(LOG, "a", encoding="utf-8") as log:
            log.write(json.dumps({"path": self.path, "beta": self.headers.get("anthropic-beta"), "body": body},
                                 ensure_ascii=False) + "\n")
        gemini = ":generateContent" in self.path
        if gemini:
            text = "\n".join(p.get("text", "") for p in body["contents"][0]["parts"])
            system = " ".join(p.get("text", "") for p in body["systemInstruction"]["parts"])
        else:
            text = user_text(body)
            system = body.get("system", "")
            system = system if isinstance(system, str) else " ".join(b.get("text", "") for b in system)
        answer = (mapping_answer(text) if "eşleştiriyorsun" in system
                  else key_answer(text) if "cevap anahtarı çıkaran" in system else analysis_answer(text))
        reply = {
            "candidates": [{"content": {"role": "model", "parts": [{"text": answer}]}, "finishReason": "STOP"}],
            "modelVersion": self.path.split("/models/")[1].split(":")[0],
        } if gemini else {
            "id": "msg_test", "type": "message", "role": "assistant", "model": body["model"],
            "content": [{"type": "text", "text": answer}],
            "stop_reason": "end_turn", "stop_sequence": None,
            "usage": {"input_tokens": 100, "output_tokens": 100},
        }
        data = json.dumps(reply, ensure_ascii=False).encode()
        self.send_response(200)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)

    def log_message(self, *args):
        pass


ThreadingHTTPServer(("127.0.0.1", PORT), Handler).serve_forever()
