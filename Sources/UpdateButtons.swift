/// A button that can answer the updater, in the panel or in Settings.
enum UpdateButton: Equatable, Hashable {
    case check, skip, later, install, cancel

    func title(for status: UpdateStatus) -> String {
        switch self {
        case .check: return "Check Now"
        case .skip: return "Skip This Version"
        case .later: return "Later"
        case .cancel: return "Cancel"
        case .install:
            if case .readyToInstall = status { return "Restart to Update" }
            return "Install Update"
        }
    }

    /// The one gold button; the rest are quiet.
    var isProminent: Bool { self == .install }
}

extension UpdateStatus {
    /// The buttons that apply now, left to right.
    func buttons(awaitingChoice: Bool, canCancel: Bool) -> [UpdateButton] {
        switch self {
        case .available, .readyToInstall:
            return awaitingChoice ? [.skip, .later, .install] : [.check]
        case .checking, .downloading:
            return canCancel ? [.cancel] : []
        case .preparing, .installing:
            return []
        case .idle, .upToDate, .failed:
            return [.check]
        }
    }

    /// Work with no progress figure to show.
    var showsSpinner: Bool {
        switch self {
        case .checking, .preparing, .installing: return true
        default: return false
        }
    }
}
