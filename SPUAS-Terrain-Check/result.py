import sys,json
from pathlib import Path
p=Path(sys.argv[1])
r=json.loads((p/'terrain-check-request.json').read_text())
report=p/'Logs'/('terrain-check-'+r['id']+'.txt')
print(report.read_text().strip() if report.exists() else 'PENDING: switch to Unity and choose Assets > Refresh; wait for script compilation.')
