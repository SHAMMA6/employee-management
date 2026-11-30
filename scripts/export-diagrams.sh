#!/usr/bin/env sh
# Exports every Mermaid diagram in documentation/diagrams (*.mmd) to SVG and PNG, so they can be read without a
# Mermaid renderer (e.g. inside the submission zip). Uses @mermaid-js/mermaid-cli (MIT) through npx.
#
# Usage: ./scripts/export-diagrams.sh
#   CHROME_PATH=/path/to/chrome  reuse an installed Chrome/Chromium instead of letting Puppeteer download one.
set -eu

ROOT=$(cd "$(dirname "$0")/.." && pwd)
DIR="$ROOT/documentation/diagrams"
MMDC_VERSION="11.17.1"
CONFIG=$(mktemp)
trap 'rm -f "$CONFIG"' EXIT

if [ -n "${CHROME_PATH:-}" ]; then
  printf '{ "executablePath": "%s", "args": ["--no-sandbox"] }\n' "$CHROME_PATH" > "$CONFIG"
  export PUPPETEER_SKIP_DOWNLOAD=1
else
  printf '{ "args": ["--no-sandbox"] }\n' > "$CONFIG"
fi

for source in "$DIR"/*.mmd; do
  name=$(basename "$source" .mmd)
  echo "Exporting $name"
  npx -y "@mermaid-js/mermaid-cli@$MMDC_VERSION" -p "$CONFIG" -i "$source" -o "$DIR/$name.svg" -b white -q
  npx -y "@mermaid-js/mermaid-cli@$MMDC_VERSION" -p "$CONFIG" -i "$source" -o "$DIR/$name.png" -b white -s 2 -q
done
echo "Done: $DIR"
