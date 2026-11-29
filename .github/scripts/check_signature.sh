#!/bin/bash
# Checks Slit.app's signature before it ships.
#
# 1. Without a Team ID (ad-hoc or Slit's own certificate) the hardened runtime
#    must be off: under it macOS refuses Sparkle.framework and Slit crashes at
#    launch on users' Macs while still starting on GitHub's. That broke v1.1.
# 2. When signed with Slit's certificate, the requirement macOS stores with
#    the permissions must name that certificate, so grants survive updates.
#
# Usage: check_signature.sh [--require-certificate]
set -euo pipefail

# SHA-1 of the "Slit Code Signing" certificate. Changing certificates makes
# every user grant the permissions again, so a different one fails the build.
expected_leaf="afabe23de641497ddc9cd011865eff0ae98698c6"
bundle_id="com.alfonsomulet.slit"

for code in Slit.app Slit.app/Contents/Frameworks/Sparkle.framework; do
    info=$(codesign -dv "$code" 2>&1)
    echo "$code: $(echo "$info" | grep -E '^(CodeDirectory|TeamIdentifier|Authority)' | tr '\n' ' ')"
    if echo "$info" | grep -q 'TeamIdentifier=not set' && echo "$info" | grep -q 'flags=.*runtime'; then
        echo "::error::$code has the hardened runtime but no Team ID; it will crash at launch"
        exit 1
    fi
done

requirement=$(codesign -d -r- Slit.app 2>&1 | grep '^designated' || true)
echo "Slit.app $requirement"
if echo "$requirement" | grep -q "certificate leaf = H\"$expected_leaf\""; then
    if ! echo "$requirement" | grep -q "identifier \"$bundle_id\""; then
        echo "::error::Designated requirement does not name $bundle_id"
        exit 1
    fi
    echo "Signed with Slit's certificate: permissions will survive updates."
elif [ "${1:-}" = "--require-certificate" ]; then
    echo "::error::Slit.app is not signed with the Slit Code Signing certificate"
    exit 1
else
    echo "::notice::Not signed with Slit's certificate; permissions will not survive updates"
fi
