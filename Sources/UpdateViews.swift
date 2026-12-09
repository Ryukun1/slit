import SwiftUI

/// The buttons that apply to the updater right now, with a spinner while it
/// works on something that has no progress figure.
struct UpdateButtonsRow: View {
    @ObservedObject var updater: Updater
    /// Leaves out "Check Now", for places that have their own check row.
    var includesCheck = true

    var body: some View {
        HStack(spacing: 6) {
            if updater.status.showsSpinner {
                ProgressView().controlSize(.small)
            }
            ForEach(buttons, id: \.self) { button in
                PillButton(title: button.title(for: updater.status),
                           prominent: button.isProminent) {
                    perform(button)
                }
            }
        }
    }

    private var buttons: [UpdateButton] {
        let all = updater.status.buttons(
            awaitingChoice: updater.awaitingChoice, canCancel: updater.canCancel
        )
        return includesCheck ? all : all.filter { $0 != .check }
    }

    private func perform(_ button: UpdateButton) {
        switch button {
        case .check: updater.checkInPlace()
        case .skip: updater.skipThisVersion()
        case .later: updater.later()
        case .install: updater.install()
        case .cancel: updater.cancel()
        }
    }
}

/// What the updater is doing: a message, a progress bar while downloading,
/// and the buttons that apply.
struct UpdateStatusCard: View {
    @ObservedObject var updater: Updater
    var includesCheck = true

    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            HStack(spacing: 10) {
                IconBadge(symbol: symbol, color: tint)
                Text(updater.status.message)
                    .slitFont(12, .medium)
                    .foregroundStyle(SlitPalette.ink)
                    .fixedSize(horizontal: false, vertical: true)
                    .contentTransition(.opacity)
                Spacer(minLength: 6)
            }
            if let progress = updater.status.progress {
                ProgressView(value: progress)
                    .progressViewStyle(.linear)
                    .tint(SlitPalette.accent)
                    .transition(.opacity)
            }
            HStack {
                Spacer(minLength: 0)
                UpdateButtonsRow(updater: updater, includesCheck: includesCheck)
            }
        }
        .padding(10)
        .tintedCard(tint)
        .animation(PanelMotion.fade, value: updater.status)
        .animation(PanelMotion.fade, value: updater.awaitingChoice)
    }

    private var tint: Color {
        if case .failed = updater.status { return PanelColor.red }
        return PanelColor.green
    }

    private var symbol: String {
        switch updater.status {
        case .failed: return "exclamationmark.triangle.fill"
        case .upToDate: return "checkmark"
        default: return "arrow.down"
        }
    }
}
