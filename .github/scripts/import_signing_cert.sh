#!/bin/bash
# Puts Slit's own code-signing certificate into a throwaway keychain on the
# runner and tells build_app.sh to sign with it.
#
# macOS keys Slit's Screen Recording and Accessibility grants to "bundle id
# com.alfonsomulet.slit, signed by this certificate". Signing every build
# with the same certificate is what lets those grants survive updates; an
# ad-hoc signature is keyed to the build's own hash and breaks them each time.
#
# Usage: import_signing_cert.sh [--required]
# Needs SLIT_SIGNING_P12 (base64 .p12) and SLIT_SIGNING_P12_PASSWORD.
set -euo pipefail

if [ -z "${SLIT_SIGNING_P12:-}" ] || [ -z "${SLIT_SIGNING_P12_PASSWORD:-}" ]; then
    if [ "${1:-}" = "--required" ]; then
        echo "::error::The SLIT_SIGNING_P12 / SLIT_SIGNING_P12_PASSWORD secrets are missing"
        exit 1
    fi
    echo "::notice::No signing certificate available; this build will be ad-hoc signed"
    exit 0
fi

keychain="$RUNNER_TEMP/slit-signing.keychain-db"
keychain_password=$(openssl rand -hex 16)
p12="$RUNNER_TEMP/slit-signing.p12"
trap 'rm -f "$p12"' EXIT

security create-keychain -p "$keychain_password" "$keychain"
security set-keychain-settings -lut 3600 "$keychain"
security unlock-keychain -p "$keychain_password" "$keychain"
echo "$SLIT_SIGNING_P12" | base64 --decode > "$p12"
security import "$p12" -k "$keychain" -P "$SLIT_SIGNING_P12_PASSWORD" -T /usr/bin/codesign >/dev/null
# Lets codesign use the key without a password prompt.
security set-key-partition-list -S apple-tool:,apple: -s -k "$keychain_password" "$keychain" >/dev/null
# shellcheck disable=SC2046
security list-keychains -d user -s "$keychain" $(security list-keychains -d user | tr -d '"')

identity=$(security find-identity -p codesigning "$keychain" \
    | grep '"Slit Code Signing"' | head -1 | awk '{print $2}')
if [ -z "$identity" ]; then
    echo "::error::The imported .p12 has no 'Slit Code Signing' identity"
    exit 1
fi
echo "Signing identity: $identity"
{
    echo "SIGN_IDENTITY=$identity"
    echo "SIGN_SELF_SIGNED=true"
} >> "$GITHUB_ENV"
