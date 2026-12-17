import csv
import html
import sys
from pathlib import Path

import argparse

parser = argparse.ArgumentParser()
parser.add_argument("source", type=Path)
parser.add_argument("output", type=Path)
parser.add_argument("resource", type=Path, nargs="?")
parser.add_argument("--sessions", type=Path)
parser.add_argument("--comparison", type=Path)
args = parser.parse_args()

source = args.source
output = args.output

with source.open(newline="") as f:
    records = list(csv.DictReader(f))

def esc(value):
    return html.escape(str(value))

rows = []

for r in records:
    status = r["status"]
    color = "#22c55e" if status == "PASS" else "#ef4444"

    rows.append(f"""
    <tr>
      <td>{esc(r["milestone"])}</td>
      <td style="color:{color}">{esc(status)}</td>
      <td>{esc(r["fps"])}</td>
      <td>{esc(r["rendered_frames"])}</td>
      <td>{esc(r["resolution"])}</td>
      <td>{esc(r.get("wall_seconds") or "—")}</td>
      <td>{esc(r.get("calculated_fps") or "—")}</td>
      <td>{esc(r.get("timing") or "unverified")}</td>
    </tr>
    """)

passed = sum(r["status"] == "PASS" for r in records)

page = """<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>SPUAS2 Benchmark Dashboard</title>
<style>
body{background:#0b1220;color:#e2e8f0;font-family:system-ui;
     max-width:1100px;margin:50px auto;padding:24px}
h1{font-size:30px;margin-bottom:8px}
p{color:#94a3b8}
.cards{display:flex;gap:16px;margin:28px 0}
.card{flex:1;background:#172235;padding:24px;border-radius:12px}
.card strong{display:block;font-size:34px;margin-top:10px}
table{width:100%;border-collapse:collapse;background:#172235}
th,td{text-align:left;padding:18px;border-bottom:1px solid #334155}
th{color:#94a3b8}
input{background:#172235;color:white;border:1px solid #475569;
      padding:12px;border-radius:6px;margin-bottom:16px}
</style>
</head>
<body>
<h1>SPUAS2</h1>
<p>Simulation benchmark dashboard | Recorded validation results</p>
<div class="cards">
<div class="card">Benchmark records<strong>RECORDS</strong></div>
<div class="card">Passed<strong style="color:#22c55e">PASSED</strong></div>
</div>
<input id="search" placeholder="Filter benchmarks" aria-label="Filter benchmarks">
<table>
<thead><tr>
<th>Milestone</th><th>Status</th><th>FPS</th>
<th>Rendered frames</th><th>Resolution</th><th>Wall time (s)</th><th>Calculated FPS</th><th>Timing</th>
</tr></thead>
<tbody>ROWS</tbody>
</table>
<script>
document.getElementById("search").addEventListener("input",function(){
  const query=this.value.toLowerCase();
  document.querySelectorAll("tbody tr").forEach(row=>{
    row.hidden=!row.textContent.toLowerCase().includes(query);
  });
});
</script>
</body>
</html>
"""

page = page.replace("RECORDS", str(len(records)))
page = page.replace("PASSED", str(passed))
page = page.replace("ROWS", "".join(rows))


# Optional resource session report
if args.resource:
    import json
    from resource_summary import summarize

    samples = [
        json.loads(line)
        for line in args.resource.read_text().splitlines()
        if line.strip()
    ]

    stats = summarize(samples)
    cpu_max = max(100, stats["cpu_peak_percent"])
    ram_max = max(1, stats["ram_peak_mib"])

    resource_rows = []

    for sample in samples:
        cpu = float(sample["cpu_percent"])
        ram = float(sample["rss_mib"])
        elapsed = float(sample["elapsed_s"])

        resource_rows.append(f"""
        <tr>
          <td>{elapsed:.1f} s</td>
          <td><meter min="0" max="{cpu_max}" value="{cpu}"></meter>
              {cpu:.1f}%</td>
          <td><meter min="0" max="{ram_max}" value="{ram}"></meter>
              {ram:.1f} MiB</td>
        </tr>
        """)

    section = f"""
    <h2>Resource monitoring</h2>
    <div class="cards">
      <div class="card">Average CPU
        <strong>{stats["cpu_mean_percent"]}%</strong>
      </div>
      <div class="card">Peak RAM
        <strong>{stats["ram_peak_mib"]} MiB</strong>
      </div>
      <div class="card">Samples
        <strong>{stats["samples"]}</strong>
      </div>
    </div>
    <table>
      <thead><tr>
        <th>Elapsed time</th><th>CPU</th><th>Memory</th>
      </tr></thead>
      <tbody>{"".join(resource_rows)}</tbody>
    </table>
    """

    page = page.replace("</body>", section + "</body>")


# Session registry integration
if args.sessions:
    import json

    index = json.loads(args.sessions.read_text())
    session_rows = []

    for session in index["sessions"]:
        status = esc(session["status"])
        session_id = esc(session.get("session_id", "-"))
        commit = esc(session.get("commit", "-")[:12])
        created = esc(session.get("created_utc", "-"))
        verified = esc(session.get("verified", 0))
        total = esc(session.get("artifacts", 0))

        session_rows.append(f"""
        <tr>
          <td>{session_id}</td>
          <td>{created}</td>
          <td>{commit}</td>
          <td>{verified}/{total}</td>
          <td>{status}</td>
        </tr>
        """)

    section = f"""
    <h2>Session registry</h2>
    <p>Sessions: {index["total_sessions"]} |
    Verified: {index["verified_sessions"]}</p>
    <table>
    <thead><tr>
      <th>Session ID</th><th>Created UTC</th>
      <th>Git version</th><th>Evidence</th><th>Status</th>
    </tr></thead>
    <tbody>{"".join(session_rows)}</tbody>
    </table>
    """

    page = page.replace("</body>", section + "</body>")


# Benchmark comparison integration
if args.comparison:
    import json

    report = json.loads(args.comparison.read_text())
    comparison_rows = []

    for r in report["comparisons"]:
        before = r.get("baseline_fps", "-")
        after = r.get("candidate_fps", "-")
        change = r.get("change_percent")

        change_text = (
            f"{change:+.2f}%" if change is not None else "N/A"
        )

        comparison_rows.append(f"""
        <tr>
          <td>{esc(r["milestone"])}</td>
          <td>{esc(r["resolution"])}</td>
          <td>{esc(before)}</td>
          <td>{esc(after)}</td>
          <td>{esc(change_text)}</td>
        </tr>
        """)

    section = f"""
    <h2>Benchmark comparison</h2>
    <p>Recorded software rendering measurements</p>
    <table>
    <thead><tr>
      <th>Milestone</th><th>Resolution</th>
      <th>Baseline FPS</th><th>Candidate FPS</th><th>Change</th>
    </tr></thead>
    <tbody>{"".join(comparison_rows)}</tbody>
    </table>
    """

    page = page.replace("</body>", section + "</body>")

output.parent.mkdir(parents=True, exist_ok=True)
output.write_text(page, encoding="utf-8")
print(f"Dashboard generated: {output}")
