import Testing
@testable import TextReaderHelper

@Suite("Stale permission reset after an update")
struct StalePermissionResetTests {
    @Test("A new build resets every permission that is not granted")
    func newBuildResetsMissing() {
        let kinds = StalePermissionReset.kindsToReset(
            granted: [.screenRecording: false, .accessibility: false],
            buildID: "new", lastResetBuildID: "old"
        )
        #expect(Set(kinds) == [.screenRecording, .accessibility])
    }

    @Test("A granted permission is never reset")
    func grantedIsKept() {
        let kinds = StalePermissionReset.kindsToReset(
            granted: [.screenRecording: true, .accessibility: false],
            buildID: "new", lastResetBuildID: "old"
        )
        #expect(kinds == [.accessibility])
    }

    @Test("The same build resets only once")
    func sameBuildDoesNothing() {
        let kinds = StalePermissionReset.kindsToReset(
            granted: [.screenRecording: false, .accessibility: false],
            buildID: "same", lastResetBuildID: "same"
        )
        #expect(kinds.isEmpty)
    }

    @Test("A first launch with nothing stored resets what is missing")
    func firstLaunch() {
        let kinds = StalePermissionReset.kindsToReset(
            granted: [.screenRecording: false, .accessibility: true],
            buildID: "new", lastResetBuildID: nil
        )
        #expect(kinds == [.screenRecording])
    }

    @Test("Nothing is reset when everything is granted")
    func allGranted() {
        let kinds = StalePermissionReset.kindsToReset(
            granted: [.screenRecording: true, .accessibility: true],
            buildID: "new", lastResetBuildID: "old"
        )
        #expect(kinds.isEmpty)
    }

    @Test("An unknown build identity never resets")
    func emptyBuildID() {
        let kinds = StalePermissionReset.kindsToReset(
            granted: [.screenRecording: false, .accessibility: false],
            buildID: "", lastResetBuildID: nil
        )
        #expect(kinds.isEmpty)
    }
}
