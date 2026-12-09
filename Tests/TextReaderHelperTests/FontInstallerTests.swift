import Foundation
import Testing
@testable import TextReaderHelper

@Suite("Installing OpenDyslexic for other apps")
struct FontInstallerTests {
    private let root: URL
    private let source: URL
    private let fonts: URL

    init() throws {
        root = FileManager.default.temporaryDirectory
            .appendingPathComponent("FontInstallerTests-\(UUID().uuidString)")
        source = root.appendingPathComponent("source")
        fonts = root.appendingPathComponent("Library/Fonts")
        try FileManager.default.createDirectory(at: source, withIntermediateDirectories: true)
        for file in FontInstaller.files {
            try Data("font \(file)".utf8).write(to: source.appendingPathComponent(file))
        }
    }

    private func sourceURL(_ file: String) -> URL? {
        let url = source.appendingPathComponent(file)
        return FileManager.default.fileExists(atPath: url.path) ? url : nil
    }

    @Test("Not installed until both faces are in the fonts folder")
    func notInstalledAtFirst() {
        #expect(!FontInstaller.isInstalled(in: fonts))
    }

    @Test("Installing copies both faces, creating the folder if needed")
    func installs() throws {
        try FontInstaller.install(from: sourceURL, to: fonts)
        #expect(FontInstaller.isInstalled(in: fonts))
        for file in FontInstaller.files {
            #expect(FileManager.default.fileExists(atPath: fonts.appendingPathComponent(file).path))
        }
    }

    @Test("Installing again replaces the old copies instead of failing")
    func reinstalls() throws {
        try FontInstaller.install(from: sourceURL, to: fonts)
        try FontInstaller.install(from: sourceURL, to: fonts)
        #expect(FontInstaller.isInstalled(in: fonts))
    }

    @Test("Removing takes both faces out")
    func removes() throws {
        try FontInstaller.install(from: sourceURL, to: fonts)
        try FontInstaller.remove(from: fonts)
        #expect(!FontInstaller.isInstalled(in: fonts))
    }

    @Test("A missing bundled font is an error, and nothing half-installs")
    func missingSource() {
        #expect(throws: FontInstaller.InstallError.self) {
            try FontInstaller.install(from: { _ in nil }, to: fonts)
        }
        #expect(!FontInstaller.isInstalled(in: fonts))
    }

    @Test("The browser style names the installed family and leaves icon fonts alone")
    func browserStyle() {
        #expect(FontInstaller.browserStyle.contains("\"OpenDyslexic\""))
        #expect(FontInstaller.browserStyle.contains("!important"))
        #expect(FontInstaller.browserStyle.contains("material"))
    }

    @Test("The selector is one line, so no stray space turns into a descendant match")
    func selectorOnOneLine() throws {
        let selector = try #require(FontInstaller.browserStyle
            .split(separator: "\n").first { $0.contains("{") })
        #expect(selector.hasPrefix("*:not("))
        #expect(!selector.contains(") :"))
    }
}
