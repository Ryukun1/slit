import Foundation

/// Puts OpenDyslexic into the person's own fonts folder so every app on the
/// Mac can use it: pick it in Pages, Notes, an editor, or have websites use
/// it with `browserStyle`. Nothing outside `~/Library/Fonts` is touched, and
/// it can be removed again the same way (or in Font Book).
enum FontInstaller {
    static let files = ["OpenDyslexic-Regular.otf", "OpenDyslexic-Bold.otf"]

    enum InstallError: LocalizedError {
        case missingFont(String)

        var errorDescription: String? {
            switch self {
            case .missingFont(let file): "Slit's copy of \(file) is missing."
            }
        }
    }

    /// `~/Library/Fonts`, where macOS looks for fonts installed for one person.
    static var userFontsFolder: URL {
        FileManager.default.homeDirectoryForCurrentUser
            .appendingPathComponent("Library/Fonts", isDirectory: true)
    }

    /// Where Slit's own copies are.
    static func bundledFont(_ file: String) -> URL? {
        let name = (file as NSString).deletingPathExtension
        return ResourceBundle.url(forResource: name, withExtension: "otf")
    }

    static func isInstalled(in folder: URL = userFontsFolder) -> Bool {
        files.allSatisfy {
            FileManager.default.fileExists(atPath: folder.appendingPathComponent($0).path)
        }
    }

    /// Copies both faces into `folder`, replacing older copies. Checks every
    /// source first, so a missing one installs nothing.
    static func install(
        from source: (String) -> URL? = bundledFont, to folder: URL = userFontsFolder
    ) throws {
        let sources = try files.map { file in
            guard let url = source(file) else { throw InstallError.missingFont(file) }
            return (file, url)
        }
        let manager = FileManager.default
        try manager.createDirectory(at: folder, withIntermediateDirectories: true)
        for (file, url) in sources {
            let destination = folder.appendingPathComponent(file)
            if manager.fileExists(atPath: destination.path) {
                try manager.removeItem(at: destination)
            }
            try manager.copyItem(at: url, to: destination)
        }
    }

    static func remove(from folder: URL = userFontsFolder) throws {
        let manager = FileManager.default
        for file in files {
            let url = folder.appendingPathComponent(file)
            if manager.fileExists(atPath: url.path) {
                try manager.removeItem(at: url)
            }
        }
    }

    /// A style rule for a browser style extension (such as Stylus) that sets
    /// every website in OpenDyslexic. Needs the font installed. Icon fonts
    /// and code keep their own fonts, or icons would turn into words. The
    /// selector stays on one line: a line break inside it would change what
    /// it matches.
    static let browserStyle = """
    /* Slit: every website in OpenDyslexic. Needs the font installed from Slit. */
    *:not(i):not(code):not(pre):not(kbd):not(samp):not(svg):not(svg *):not([class*="icon"]):not([class*="Icon"]):not([class*="material"]):not([class^="fa"]):not([class*=" fa"]):not([class*="glyph"]) {
        font-family: "OpenDyslexic", sans-serif !important;
    }
    """
}
