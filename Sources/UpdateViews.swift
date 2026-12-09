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

/// The panel's "Check for Updates" row. While checking, its arrows spin and
/// the title blurs into "Checking…"; the answer then morphs in (a checkmark
/// and "You're up to date") and settles back after a few seconds.
struct UpdateCheckRow: View {
    @ObservedObject var updater: Updater
    let perform: () -> Void

    @State private var hovering = false
    /// Shows "You're up to date" for a moment after a check.
    @State private var showsAnswer = false

    private static let answerDuration: Duration = .seconds(4)

    private enum Phase: Equatable { case ready, checking, upToDate }

    var body: some View {
        Button(action: perform) {
            HStack(spacing: 10) {
                badge
                VStack(alignment: .leading, spacing: 1) {
                    Text(title)
                        .slitFont(13)
                        .foregroundStyle(SlitPalette.ink)
                        .id(title)
                        .transition(.blurReplace)
                    if let subtitle {
                        Text(subtitle)
                            .slitFont(11)
                            .foregroundStyle(SlitPalette.inkSoft)
                            .transition(.blurReplace)
                    }
                }
                Spacer(minLength: 8)
            }
            .padding(.horizontal, 12)
            .padding(.vertical, 6)
            .background(
                RoundedRectangle(cornerRadius: 8, style: .continuous)
                    .fill(hovering && phase == .ready ? PanelColor.hover : .clear)
                    .padding(.horizontal, 4)
            )
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .disabled(phase == .checking)
        .onHover { hovering = $0 }
        .animation(.smooth(duration: 0.4), value: phase)
        .onChange(of: updater.status) { _, status in
            if status == .upToDate { showsAnswer = true }
        }
        .task(id: showsAnswer) {
            guard showsAnswer else { return }
            try? await Task.sleep(for: Self.answerDuration)
            showsAnswer = false
        }
        .accessibilityLabel(subtitle.map { "\(title), \($0)" } ?? title)
    }

    private var phase: Phase {
        switch updater.status {
        case .checking: return .checking
        case .upToDate where showsAnswer: return .upToDate
        default: return .ready
        }
    }

    private var title: String {
        switch phase {
        case .ready: return "Check for Updates"
        case .checking: return "Checking…"
        case .upToDate: return "You're up to date"
        }
    }

    private var subtitle: String? {
        phase == .upToDate ? "Slit \(Updater.currentVersion) is the latest" : nil
    }

    /// The green badge: arrows that spin while checking, then a checkmark.
    private var badge: some View {
        TimelineView(.animation(paused: phase != .checking)) { context in
            Image(systemName: phase == .upToDate ? "checkmark" : "arrow.triangle.2.circlepath")
                .font(.system(size: 11, weight: .bold))
                .foregroundStyle(.white)
                .contentTransition(.symbolEffect(.replace))
                .rotationEffect(phase == .checking ? Self.spin(at: context.date) : .zero)
                .symbolEffect(.bounce, value: phase == .upToDate)
                .frame(width: 22, height: 22)
                .background(
                    RoundedRectangle(cornerRadius: 6, style: .continuous)
                        .fill(PanelColor.green.gradient)
                        .shadow(color: PanelColor.green.opacity(phase == .ready ? 0 : 0.55),
                                radius: phase == .ready ? 0 : 6)
                )
        }
    }

    /// One turn every 0.9 s.
    private static func spin(at date: Date) -> Angle {
        let turn = date.timeIntervalSinceReferenceDate.truncatingRemainder(dividingBy: 0.9) / 0.9
        return .degrees(turn * 360)
    }
}
