import Foundation
import Testing
@testable import TextReaderHelper

@Suite("Finding Slit's bundled resources")
struct ResourceBundleTests {
    private static let app = URL(fileURLWithPath: "/Applications/Slit.app")

    @Test("Inside Slit.app it looks in Contents/Resources first")
    func appLayoutFirst() {
        let candidates = ResourceBundle.candidates(
            mainResourceURL: Self.app.appendingPathComponent("Contents/Resources"),
            mainBundleURL: Self.app,
            executableURL: Self.app.appendingPathComponent("Contents/MacOS/TextReaderHelper"),
            codeBundleURL: Self.app
        )
        #expect(candidates.first?.path
            == "/Applications/Slit.app/Contents/Resources/\(ResourceBundle.name)")
    }

    @Test("It never relies on the folder the app was built in")
    func noBuildMachinePath() {
        let candidates = ResourceBundle.candidates(
            mainResourceURL: nil, mainBundleURL: Self.app,
            executableURL: nil, codeBundleURL: nil
        )
        #expect(candidates.allSatisfy { $0.path.hasPrefix(Self.app.path) })
    }

    @Test("It picks the first candidate that exists, or none")
    func picksExisting() {
        let a = URL(fileURLWithPath: "/a"), b = URL(fileURLWithPath: "/b")
        #expect(ResourceBundle.firstExisting([a, b]) { $0 == b } == b)
        #expect(ResourceBundle.firstExisting([a, b]) { _ in false } == nil)
    }

    @Test("The OpenDyslexic fonts are found where tests run", arguments: ["OpenDyslexic-Regular", "OpenDyslexic-Bold"])
    func findsFonts(name: String) {
        #expect(ResourceBundle.url(forResource: name, withExtension: "otf") != nil)
    }
}
