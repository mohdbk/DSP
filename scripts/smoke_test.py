"""
End-to-end smoke test for DSP, run against the gateway while the Aspire AppHost is running.

Walks the default workflow:
  citizen submits → payment requested → document uploaded → citizen pays → under review →
  officer returns for correction → citizen resubmits → officer approves → notifications delivered,
plus back-office search on any field and the Service Studio process lifecycle (validate, save, publish).

Uses DEVELOPMENT tokens minted by the gateway (/dev/token). Standard library only.

    python scripts/smoke_test.py [--gateway http://localhost:8080]
"""
from __future__ import annotations

import argparse
import json
import pathlib
import sys
import time
import urllib.error
import urllib.request
import uuid

GATEWAY = "http://localhost:8080"
ALL_STAFF_PERMISSIONS = [
    "dashboard.view", "catalog.view", "catalog.edit", "catalog.publish", "applications.view",
    "tasks.view", "tasks.work", "tasks.reassign", "payments.view", "documents.view",
    "workflows.view", "workflows.design", "workflows.publish", "registry.view", "registry.manage", "registry.types.manage", "workflows.connectors.manage", "certificates.manage",
    "access.view", "access.roles.manage", "access.assignments.manage",
]


class ApiError(Exception):
    pass


def call(method: str, path: str, token: str | None = None, body=None, *, raw: bytes | None = None,
         content_type: str = "application/json", expect=(200, 201, 204)):
    data = raw if raw is not None else (json.dumps(body).encode() if body is not None else None)
    request = urllib.request.Request(GATEWAY + path, data=data, method=method)
    if data is not None:
        request.add_header("Content-Type", content_type)
    if token:
        request.add_header("Authorization", f"Bearer {token}")
    try:
        with urllib.request.urlopen(request, timeout=30) as response:
            text = response.read().decode()
            status = response.status
    except urllib.error.HTTPError as e:
        text, status = e.read().decode(), e.code
    if status not in expect:
        raise ApiError(f"{method} {path} → {status}: {text[:800]}")
    return json.loads(text) if text else None


def token(kind: str, **claims) -> str:
    return call("POST", "/dev/token", body={"kind": kind, **claims})["access_token"]


def items(path: str, token: str | None = None, page_size: int = 100) -> list:
    """Every item of a list endpoint (the platform list contract: { items, page, pageSize, totalCount })."""
    sep = "&" if "?" in path else "?"
    collected, page = [], 1
    while True:
        result = call("GET", f"{path}{sep}page={page}&pageSize={page_size}", token)
        collected += result["items"]
        if len(collected) >= result["totalCount"] or not result["items"]:
            return collected
        page += 1


def wait_for(description: str, probe, timeout: float = 60):
    deadline = time.time() + timeout
    last = None
    while time.time() < deadline:
        try:
            last = probe()
            if last:
                return last
        except ApiError as e:
            last = str(e)
        time.sleep(1)
    raise TimeoutError(f"Timed out waiting for: {description} (last: {str(last)[:300]})")


def step(text: str):
    print(f"\n▶ {text}")


def ok(text: str):
    print(f"  ✔ {text}")


def multipart(fields: dict[str, str], file_field: str, filename: str, content: bytes, mime: str):
    boundary = uuid.uuid4().hex
    parts = []
    for name, value in fields.items():
        parts.append(f'--{boundary}\r\nContent-Disposition: form-data; name="{name}"\r\n\r\n{value}\r\n'.encode())
    parts.append(f'--{boundary}\r\nContent-Disposition: form-data; name="{file_field}"; filename="{filename}"\r\n'
                 f"Content-Type: {mime}\r\n\r\n".encode() + content + b"\r\n")
    parts.append(f"--{boundary}--\r\n".encode())
    return b"".join(parts), f"multipart/form-data; boundary={boundary}"


TEST_SERVICE_CODE = "DSP-SMOKE-TEST"
FIXTURE = pathlib.Path(__file__).with_name("fixtures") / "smoke-test-service.json"


def ensure_test_service(admin: str) -> str:
    """The catalogue only holds the ministry's real (external) services, so the test brings its own internal
    service with a form + workflow: created/published once, activated for the run, deactivated afterwards."""
    existing = next((s for s in items(f"/api/catalog/admin/services?q={TEST_SERVICE_CODE}", admin) if s["code"] == TEST_SERVICE_CODE), None)
    if existing is None:
        document = json.loads(FIXTURE.read_text(encoding="utf-8"))
        existing = call("POST", "/api/catalog/admin/services", admin, {"document": document})
        call("POST", f"/api/catalog/admin/services/{existing['id']}/draft/publish", admin)
    call("POST", f"/api/catalog/admin/services/{existing['id']}/activate", admin)
    return existing["id"]


def main() -> int:
    global GATEWAY
    parser = argparse.ArgumentParser()
    parser.add_argument("--gateway", default=GATEWAY)
    GATEWAY = parser.parse_args().gateway.rstrip("/")

    suffix = uuid.uuid4().hex[:6]
    citizen = token("citizen", sub=f"citizen-{suffix}", name="Sara Ahmed", nameAr="سارة أحمد", email=f"sara.{suffix}@example.ae")
    officer = token("staff", sub="officer@dsp.local", name="Officer One", roles=["officer"], permissions=ALL_STAFF_PERMISSIONS)
    test_service_id = ensure_test_service(officer)
    try:
        return run(citizen, officer, suffix)
    finally:
        call("POST", f"/api/catalog/admin/services/{test_service_id}/deactivate", officer)  # hide it from the public catalogue again


def run(citizen: str, officer: str, suffix: str) -> int:

    step("Languages (database-managed)")
    langs = call("GET", "/api/localization/languages")
    assert langs["default"] and {"ar", "en"} <= {l["code"] for l in langs["languages"]}, langs
    ui = call("GET", "/api/localization/resources/notifications/ar")
    assert "status.Approved.title" in ui, "notification templates not seeded"
    ok(f"languages {[l['code'] for l in langs['languages']]} (default {langs['default']}), templates served from the database")

    step("Public catalogue")
    topics = items("/api/catalog/topics")
    services = items("/api/catalog/services")
    service = next(s for s in services if s["code"] == TEST_SERVICE_CODE)
    found = items("/api/catalog/services?q=" + urllib.request.quote("معادلة"))
    assert any(s["id"] == service["id"] for s in found), "Arabic catalogue search failed"
    real = [s for s in services if s["code"] != TEST_SERVICE_CODE]
    assert real and all(s["applicationMode"] == "external" for s in real), "unexpected non-ministry services in the catalogue"
    ok(f"{len(topics)} topics, {len(real)} ministry services (+ the test service); Arabic search finds '{service['name']['en']}'")

    step("Validation errors use JSON paths")
    bad = None
    try:
        call("POST", "/api/applications", citizen, {"serviceId": service["id"], "data": {"student": {}}})
    except ApiError as e:
        bad = str(e)
    assert bad and ("400" in bad or "422" in bad), bad
    assert "student/fullName" in bad, bad
    ok("400 ProblemDetails with key 'student/fullName'")

    step("Citizen submits an application")
    student_name = f"Layla {suffix}"
    data = {
        "student": {"fullName": student_name, "dateOfBirth": "2009-04-12", "emiratesId": "784-2009-1234567-1"},
        "certificate": {"country": "Jordan", "schoolName": "Amman Model School", "grade": "12", "graduationDate": "2026-06-30"},
        "notes": "private note",
    }
    created = call("POST", "/api/applications", citizen, {"serviceId": service["id"], "data": data})
    app_id, reference = created["id"], created["referenceNumber"]
    ok(f"{reference} ({app_id})")

    step("Workflow: payment requested")
    detail = wait_for("PendingPayment with payment id", lambda: (
        d if (d := call("GET", f"/api/applications/{app_id}", citizen))["status"] == "PendingPayment" and d.get("paymentId") else None))
    assert detail["actionRequired"]["type"] == "Pay", detail["actionRequired"]
    ok(f"status {detail['status']}, action Pay, amount due {detail['amountDue']} {detail['currency']}")

    step("Citizen uploads a document")
    body, ctype = multipart({"applicationId": app_id, "documentType": "PASSPORT",
                             "documentTypeName": json.dumps({"ar": "نسخة جواز السفر", "en": "Passport copy"})}, "file", "passport.pdf",
                            b"%PDF-1.4\n%smoke test\n1 0 obj<<>>endobj\ntrailer<<>>\n%%EOF\n", "application/pdf")
    document = call("POST", "/api/documents", citizen, raw=body, content_type=ctype)
    docs = items(f"/api/documents/by-application/{app_id}", officer)
    assert any(d["id"] == document["id"] for d in docs)
    ok(f"uploaded {document['fileName']} ({document['size']} bytes); visible to staff")

    step("Citizen pays")
    paid = call("POST", f"/api/payments/{detail['paymentId']}/pay", citizen)
    ok(f"payment {paid['status']} ({paid['transactionReference']})")
    wait_for("UnderReview", lambda: call("GET", f"/api/applications/{app_id}", citizen)["status"] == "UnderReview")
    ok("status UnderReview")

    def open_task():
        page = call("GET", f"/api/workflow/tasks?scope=available&f.applicationId={app_id}", officer)
        return next((t for t in page["items"] if t["status"] == "Open"), None)

    step("Officer: task inbox → return for correction")
    task = wait_for("review task", open_task)
    assert task["referenceNumber"] == reference, f"task referenceNumber is {task['referenceNumber']!r}, expected {reference}"
    assert task["serviceName"].get("en"), f"task serviceName is empty: {task['serviceName']}"
    ok(f"task '{task['title']['en']}' for {task['referenceNumber']} ({task['serviceName']['en']}) in queue '{task['queue']}' with outcomes {[o['code'] for o in task['outcomes']]}")
    call("POST", f"/api/workflow/tasks/{task['id']}/claim", officer)
    call("POST", f"/api/workflow/tasks/{task['id']}/complete", officer, {"outcome": "ReturnForCorrection", "note": "Please add the school name in Arabic."})
    detail = wait_for("ReturnedForCorrection", lambda: (
        d if (d := call("GET", f"/api/applications/{app_id}", citizen))["status"] == "ReturnedForCorrection" else None))
    assert detail["actionRequired"]["type"] == "Correct"
    ok(f"citizen sees action Correct: \"{detail['actionRequired']['note']}\"")

    step("Citizen corrects and resubmits")
    data["certificate"]["schoolName"] = "مدرسة عمان النموذجية"
    call("PUT", f"/api/applications/{app_id}/data", citizen, {"data": data})
    wait_for("UnderReview again", lambda: call("GET", f"/api/applications/{app_id}", citizen)["status"] == "UnderReview")
    ok("back to UnderReview")

    step("Officer approves")
    task = wait_for("second review task", open_task)
    call("POST", f"/api/workflow/tasks/{task['id']}/complete", officer, {"outcome": "Approve"})
    detail = wait_for("Approved", lambda: (
        d if (d := call("GET", f"/api/applications/{app_id}", citizen))["status"] == "Approved" else None))
    ok("history: " + " → ".join(h["status"] for h in detail["history"]))

    step("Back office: search any field")
    by_ref = call("GET", "/api/backoffice/applications?q=" + urllib.request.quote(reference), officer)
    assert any(i["id"] == app_id for i in by_ref["items"]), "search by reference number failed"
    by_name = call("GET", "/api/backoffice/applications?q=" + urllib.request.quote(student_name), officer)
    assert any(i["id"] == app_id for i in by_name["items"]), "free-text search failed"
    by_field = call("GET", "/api/backoffice/applications?field.certificate/country=jordan", officer)
    assert any(i["id"] == app_id for i in by_field["items"]), "field search failed"
    arabic = call("GET", "/api/backoffice/applications?q=" + urllib.request.quote("مدرسه عمان"), officer)
    assert any(i["id"] == app_id for i in arabic["items"]), "Arabic-normalised search failed"
    hidden = call("GET", "/api/backoffice/applications?q=" + urllib.request.quote("private note"), officer)
    assert not any(i["id"] == app_id for i in hidden["items"]), "x-dsp-searchable:false field was searchable"
    ok("free text, field filter, Arabic normalisation and excluded field all behave")

    step("Back office: dashboard and permissions")
    dashboard = call("GET", "/api/backoffice/dashboard", officer)
    ok(f"dashboard: {dashboard['countsByStatus']}")
    try:
        call("GET", "/api/backoffice/dashboard", token("staff", sub="nobody@dsp.local", permissions=[]))
        raise AssertionError("staff without permission could read the dashboard")
    except ApiError as e:
        assert "403" in str(e), e
    try:
        call("GET", f"/api/applications/{app_id}", token("citizen", sub="someone-else"))
        raise AssertionError("another citizen could read the application")
    except ApiError as e:
        assert "404" in str(e), e
    ok("403 without permission; 404 for another citizen")

    step("Citizen notifications")
    notes = wait_for("≥4 notifications", lambda: (
        n if (n := call("GET", "/api/notifications/mine", citizen))["totalCount"] >= 4 else None), timeout=30)
    for n in notes["items"][:6]:
        print(f"    • [{n['type']}] {n['title']['en']} / {n['title']['ar']}")
    types = {n["type"] for n in notes["items"]}
    assert {"Submitted", "PendingPayment", "UnderReview", "ReturnedForCorrection", "Approved"} <= types, f"notification types missing: {types}"
    catalogue = {t["code"]: t for t in items("/api/notifications/types")}
    system = {"Submitted", "PendingPayment", "UnderReview", "ReturnedForCorrection", "Approved", "Rejected", "Cancelled", "General"}
    assert system <= catalogue.keys(), f"system notification types missing: {system - catalogue.keys()}"
    assert types <= catalogue.keys(), f"notifications use unknown types: {types - catalogue.keys()}"
    ok(f"{len(catalogue)} notification types (database-managed); e.g. Approved → icon '{catalogue['Approved']['icon']}', tone {catalogue['Approved']['tone']}")
    read = {f["value"]: f["count"] for f in call("GET", "/api/notifications/mine?pageSize=1&facets=read", citizen)["facets"]["read"]}
    ok(f"{notes['totalCount']} notifications, {read.get('false', 0)} unread (emails visible in Mailpit)")

    step("Service Studio: design, validate and publish a process")
    process = json.loads((pathlib.Path(__file__).parent.parent / "docs" / "samples" / "standard-approval.process.json").read_text(encoding="utf-8"))
    process["id"] = f"smoke-approval-{suffix}"
    broken = {**process, "start": "nowhere"}
    check = call("POST", "/api/workflow/processes/validate", officer, {"definition": broken})
    assert any(i["code"] == "start-missing" for i in check["issues"]), check
    created = call("POST", "/api/workflow/processes", officer, {"definition": broken})
    assert created["draftIssues"], "a broken draft should be saved with its issues"
    try:
        call("POST", f"/api/workflow/processes/{process['id']}/draft/publish", officer)
        raise AssertionError("a draft with errors was published")
    except ApiError as e:
        assert "400" in str(e), e
    call("PUT", f"/api/workflow/processes/{process['id']}/draft", officer, {"definition": process})
    published = call("POST", f"/api/workflow/processes/{process['id']}/draft/publish", officer)
    assert published["summary"]["publishedVersion"] == 1 and published["versions"][0]["engineVersion"], published
    assert any(p["id"] == process["id"] for p in items(f"/api/workflow/processes?q={process['id']}", officer))
    assert call("GET", "/api/workflow/processes/designer-metadata", officer)["requiredLanguages"]
    ok(f"process '{process['id']}' validated, saved, published as engine version {published['versions'][0]['engineVersion']}")
    wait_for("Catalog learns about the process", lambda: next(
        (w for w in items(f"/api/catalog/admin/workflows?f.id={process['id']}", officer) if w["id"] == process["id"] and w["isActive"]), None), timeout=30)
    ok("the Catalog lists it as a workflow services can use (ProcessPublished event)")

    print("\n✅ End-to-end smoke test passed")
    return 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except (ApiError, AssertionError, TimeoutError) as error:
        print(f"\n❌ {error}")
        sys.exit(1)
