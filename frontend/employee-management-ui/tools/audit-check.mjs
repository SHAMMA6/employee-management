// Production dependency audit with a reviewed allowlist (PLAN D-31).
// Fails on any high or critical advisory that is not listed in audit-allowlist.json.
// Usage: npm run audit:prod
import { spawnSync } from 'node:child_process';
import { readFileSync } from 'node:fs';

const GATED_SEVERITIES = new Set(['high', 'critical']);

const allowlist = JSON.parse(readFileSync(new URL('../audit-allowlist.json', import.meta.url), 'utf8'));
const allowed = new Map(allowlist.advisories.map((entry) => [entry.id, entry]));

const audit = spawnSync('npm', ['audit', '--omit=dev', '--json'], { encoding: 'utf8', shell: true });
let report;
try {
  report = JSON.parse(audit.stdout);
} catch {
  console.error('Could not parse `npm audit --json` output.');
  console.error(audit.stderr || audit.stdout);
  process.exit(2);
}
if (report.error || !report.vulnerabilities) {
  // e.g. registry unreachable: never treat a failed audit as a clean one.
  console.error('npm audit did not return a vulnerability report:', JSON.stringify(report.error ?? report));
  process.exit(2);
}

// Collect unique advisories (objects in `via`); string entries only point at other vulnerable packages.
const advisories = new Map();
for (const vulnerability of Object.values(report.vulnerabilities ?? {})) {
  for (const via of vulnerability.via) {
    if (typeof via !== 'object' || !via.url) continue;
    const id = via.url.split('/').pop();
    advisories.set(id, { id, severity: via.severity, title: via.title, packageName: via.name });
  }
}

const gated = [...advisories.values()].filter((advisory) => GATED_SEVERITIES.has(advisory.severity));
const accepted = gated.filter((advisory) => allowed.has(advisory.id));
const blocking = gated.filter((advisory) => !allowed.has(advisory.id));
const stale = [...allowed.keys()].filter((id) => !advisories.has(id));

for (const advisory of accepted) {
  console.log(`accepted  ${advisory.id}  ${advisory.severity}  ${advisory.packageName}: ${allowed.get(advisory.id).reason}`);
}
for (const id of stale) {
  console.log(`stale     ${id}  no longer reported; remove it from audit-allowlist.json`);
}
for (const advisory of blocking) {
  console.error(`BLOCKING  ${advisory.id}  ${advisory.severity}  ${advisory.packageName}: ${advisory.title}`);
}

const others = advisories.size - gated.length;
console.log(
  `\n${gated.length} high/critical (${accepted.length} accepted, ${blocking.length} blocking), ${others} lower severity.`,
);
process.exit(blocking.length > 0 ? 1 : 0);
