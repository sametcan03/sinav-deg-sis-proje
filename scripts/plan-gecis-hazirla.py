#!/usr/bin/env python3
"""3.2 geçiş kanıtı için örnek ders: vize %30, vize + final + bütünleme (açık uçlu, 100 puan), 7 öğrenci.
Durumlar: normal, finale girmeyen (FF), final barajı altında (FF), bütünlemeyle geçen, vizeye girmeyen, sınırda.
Kullanım: python3 scripts/plan-gecis-hazirla.py <api-adresi> <dekanlik-eposta> <sifre>"""
import io, json, sys, time, urllib.request, openpyxl

BASE, EMAIL, PW = sys.argv[1:4]

def call(method, path, token=None, body=None, files=None):
    headers = {"Authorization": f"Bearer {token}"} if token else {}
    data = None
    if files:
        boundary = "----sds" + str(time.time_ns())
        name, content = files
        data = (f"--{boundary}\r\nContent-Disposition: form-data; name=\"file\"; filename=\"{name}\"\r\n"
                f"Content-Type: application/octet-stream\r\n\r\n").encode() + content + f"\r\n--{boundary}--\r\n".encode()
        headers["Content-Type"] = f"multipart/form-data; boundary={boundary}"
    elif body is not None:
        data = json.dumps(body).encode(); headers["Content-Type"] = "application/json"
    req = urllib.request.Request(BASE + path, data=data, method=method, headers=headers)
    try:
        with urllib.request.urlopen(req) as r:
            text = r.read().decode(); return r.status, (json.loads(text) if text else None)
    except urllib.error.HTTPError as e:
        return e.code, e.read().decode()

def login(email, pw):
    s, b = call("POST", "/api/auth/login", body={"email": email, "password": pw}); assert s == 200, b; return b["accessToken"]

suf = str(int(time.time()))[-6:]
adm = login(EMAIL, PW)
_, me = call("GET", "/api/auth/me", adm)
s, dept = call("POST", "/api/departments", adm, {"facultyId": me["facultyId"], "name": f"TEST Geçiş Bölüm {suf}"}); assert s == 201, dept
_, terms = call("GET", "/api/terms", adm)
term = next(t for t in terms if t["status"] == "Acik")
s, u = call("POST", "/api/users", adm, {"email": f"gecis.{suf}@test.local", "fullName": "Geçiş Başkanı",
                                         "roles": ["OgretimElemani", "BolumBaskani"], "departmentId": dept["id"]}); assert s == 201, u
tmp = u["temporaryPassword"]; t0 = login(f"gecis.{suf}@test.local", tmp)
call("POST", "/api/auth/change-password", t0, {"currentPassword": tmp, "newPassword": f"Gecis{suf}Sifre"})
head = login(f"gecis.{suf}@test.local", f"Gecis{suf}Sifre")
s, course = call("POST", "/api/courses", head, {"code": f"GEC{suf}", "name": "Geçiş Kanıt Dersi", "academicTermId": term["id"],
                                                 "departmentId": dept["id"], "midtermWeight": 30}); assert s == 201, course
s, _ = call("POST", f"/api/courses/{course['id']}/instructors", head, {"userId": u["user"]["id"]}); assert s == 200

students = [("801", "Normal"), ("802", "Finale girmedi"), ("803", "Baraj alti"), ("804", "Butunlemeyle"),
            ("805", "Vizeye girmedi"), ("806", "Sinirda"), ("807", "Butunlemede de kaldi")]
scores = {"Vize": [70, 80, 90, 40, None, 50, 30], "Final": [65, None, 40, 30, 80, 45, 20], "Butunleme": [None, None, None, 75, None, None, 35]}
for typ, vals in scores.items():
    s, exam = call("POST", "/api/exams", head, {"courseId": course["id"], "name": typ, "examDate": "2026-11-20", "type": typ,
                                                "format": "AcikBiten", "questionCount": 1, "maxScore": 100, "bookletCount": 1}); assert s == 201, exam
    wb = openpyxl.Workbook(); ws = wb.active; ws.append(["OGRENCINO", "ADSOYAD", "SINAVNOTU"])
    for (no, name), v in zip(students, vals):
        ws.append([f"9{suf}{no}", name, "G" if v is None else v])
    buf = io.BytesIO(); wb.save(buf)
    s, r = call("POST", f"/api/exams/{exam['id']}/open-ended-scores", head, files=("notlar.xlsx", buf.getvalue())); assert s == 200, r
    s, r = call("POST", f"/api/exams/{exam['id']}/complete", head); assert s == 200, r  # sınav sırası: sonraki tür için tamamlanır
print(f"Hazır: {course['code']} (vize %30), 3 sınav, {len(students)} öğrenci")
