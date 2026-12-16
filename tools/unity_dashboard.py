import csv
import html
import sys
from pathlib import Path

source = Path(sys.argv[1])
output = Path(sys.argv[2])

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
<th>Rendered frames</th><th>Resolution</th>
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

output.parent.mkdir(parents=True, exist_ok=True)
output.write_text(page, encoding="utf-8")
print(f"Dashboard generated: {output}")
