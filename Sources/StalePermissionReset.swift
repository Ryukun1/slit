import Foundation
import Security

/// Clears Slit's leftover permission entries once after each update.
///
/// macOS ties a Screen Recording or Accessibility entry to the exact build
/// that was granted it. After an update the switch in System Settings still
/// looks on, but the new build is not let through, and asking again does
/// nothing because the system thinks it already answered. Removing the stale
/// entry first makes the request behave like a first launch.
enum StalePermissionReset {
    /// UserDefaults key holding the build that last cleared its entries.
    static let defaultsKey = "lastPermissionResetBuild"

    /// Which permissions to clear: the ones not granted, once per build.
    /// A granted permission is never touched.
    static func kindsToReset(
        granted: [PermissionKind: Bool],
        buildID: String,
        lastResetBuildID: String?
    ) -> [PermissionKind] {
        guard !buildID.isEmpty, buildID != lastResetBuildID else { return [] }
        return PermissionKind.allCases.filter { granted[$0] != true }
    }

    /// Identifies this exact build: the code signature's hash, which is what
    /// macOS checks, or the bundle version when it cannot be read.
    static func currentBuildID(bundle: Bundle = .main) -> String {
        signatureHash() ?? (bundle.object(forInfoDictionaryKey: "CFBundleVersion") as? String) ?? ""
    }

    private static func signatureHash() -> String? {
        var code: SecCode?
        guard SecCodeCopySelf([], &code) == errSecSuccess, let code else { return nil }
        var staticCode: SecStaticCode?
        guard SecCodeCopyStaticCode(code, [], &staticCode) == errSecSuccess,
              let staticCode else { return nil }
        var info: CFDictionary?
        guard SecCodeCopySigningInformation(staticCode, [], &info) == errSecSuccess,
              let dictionary = info as? [String: Any],
              let hash = dictionary[kSecCodeInfoUnique as String] as? Data,
              !hash.isEmpty else { return nil }
        return hash.map { String(format: "%02x", $0) }.joined()
    }
}
