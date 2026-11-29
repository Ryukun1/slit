import Foundation

/// Finds the resource bundle SwiftPM builds for Slit (the OpenDyslexic fonts).
///
/// SwiftPM's own `Bundle.module` only looks next to the app (`Slit.app/`,
/// not `Contents/Resources`) and in the folder the app was built in. A copy
/// built on another machine — every release, built on GitHub — finds neither
/// and crashes the first time a font is needed. This looks where the bundle
/// really is and returns nil instead of crashing when it is missing.
enum ResourceBundle {
    static let name = "TextReaderHelper_TextReaderHelper.bundle"

    /// Slit's resource bundle, or nil when it cannot be found.
    static let bundle: Bundle? = {
        let found = firstExisting(candidates(
            mainResourceURL: Bundle.main.resourceURL,
            mainBundleURL: Bundle.main.bundleURL,
            executableURL: Bundle.main.executableURL,
            codeBundleURL: Bundle(for: Token.self).bundleURL
        )) { FileManager.default.fileExists(atPath: $0.path) }
        return found.flatMap(Bundle.init(url:))
    }()

    static func url(forResource name: String, withExtension ext: String) -> URL? {
        bundle?.url(forResource: name, withExtension: ext)
    }

    /// Where the bundle may be, best first:
    /// 1. `Slit.app/Contents/Resources`, where `build_app.sh` puts it.
    /// 2. Next to the app, where SwiftPM itself would look.
    /// 3. Next to the executable, for `swift run`.
    /// 4. Next to the bundle holding this code, for `swift test`.
    static func candidates(
        mainResourceURL: URL?, mainBundleURL: URL?,
        executableURL: URL?, codeBundleURL: URL?
    ) -> [URL] {
        [
            mainResourceURL,
            mainBundleURL,
            executableURL?.deletingLastPathComponent(),
            codeBundleURL?.deletingLastPathComponent(),
        ]
        .compactMap { $0?.appendingPathComponent(name) }
    }

    static func firstExisting(_ candidates: [URL], exists: (URL) -> Bool) -> URL? {
        candidates.first(where: exists)
    }

    private final class Token {}
}
