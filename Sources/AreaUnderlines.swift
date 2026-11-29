import SwiftUI

/// Underlines the lines an Option-drag would select, as the drag moves.
///
/// A thin squiggle under each line shows exactly which text would be taken
/// without boxing it in or tinting it: the dragged rectangle is only a
/// gesture, and what gets selected is the lines whose centre it covers.
///
/// Squiggles are drawn like one pen stroke: line by line from the top, each
/// starting when the one above has finished, and undrawn from the bottom up.
/// `UnderlineSequence` plans the order and timing; `AreaUnderline` sizes each
/// squiggle to its text and keeps it clear of the line below.
struct AreaUnderlines: View {
    /// The lines' frames in the overlay's coordinates.
    let lines: [CGRect]
    /// Every line on the page, so a squiggle can stay out of the one below.
    var pageLines: [CGRect] = []
    var color: Color = .gray

    /// Every squiggle on screen, including ones still undrawing.
    @State private var entries: [UnderlineEntry] = []
    /// When the pen finishes what it has been asked to draw, and to undraw.
    @State private var drawPenFree = Date.distantPast
    @State private var undrawPenFree = Date.distantPast

    var body: some View {
        ZStack {
            ForEach(entries) { entry in
                UnderlineStroke(entry: entry, color: color) {
                    finishUndraw(entry.id)
                }
            }
        }
        .onAppear { update(to: lines) }
        .onChange(of: lines) { _, newLines in update(to: newLines) }
        .accessibilityHidden(true)
    }

    private func update(to newLines: [CGRect]) {
        let now = Date()
        let bands = newLines.map { AreaUnderline.band(under: $0, avoiding: pageLines) }
        let shown = entries.filter(\.visible).map(\.band.rect)
        let plan = UnderlineSequence.plan(
            from: shown, to: bands.map(\.rect),
            drawStart: newLines.isEmpty ? 0 : drawPenFree.timeIntervalSince(now),
            undrawStart: undrawPenFree.timeIntervalSince(now)
        )
        let bandsByKey = Dictionary(
            bands.map { (UnderlineSequence.key($0.rect), $0) },
            uniquingKeysWith: { first, _ in first }
        )

        var next = entries
        for step in plan.undraws {
            if let index = next.firstIndex(where: { $0.id == step.key }) {
                next[index] = next[index].with(visible: false, step: step)
            }
        }
        for step in plan.draws {
            if let index = next.firstIndex(where: { $0.id == step.key }) {
                // Caught while undrawing: draw it back from where it is.
                next[index] = next[index].with(visible: true, step: step)
            } else if let band = bandsByKey[step.key] {
                next.append(UnderlineEntry(band: band, visible: true, step: step))
            }
        }
        entries = next

        if let last = plan.draws.last {
            drawPenFree = now.addingTimeInterval(last.delay + last.duration)
        } else if newLines.isEmpty {
            drawPenFree = .distantPast
        }
        if let last = plan.undraws.last {
            undrawPenFree = now.addingTimeInterval(last.delay + last.duration)
        }
    }

    /// Drop a squiggle once it has fully undrawn, unless the drag came back
    /// to its line meanwhile.
    private func finishUndraw(_ key: String) {
        entries = entries.filter { $0.id != key || $0.visible }
    }
}

/// One squiggle and its turn in the sequence.
private struct UnderlineEntry: Identifiable, Equatable {
    let band: AreaUnderline.Band
    /// Whether it should be drawn in (true) or out (false).
    let visible: Bool
    let step: UnderlineSequence.Step

    var id: String { UnderlineSequence.key(band.rect) }

    func with(visible: Bool, step: UnderlineSequence.Step) -> UnderlineEntry {
        UnderlineEntry(band: band, visible: visible, step: step)
    }
}

/// A single squiggle that draws itself in or out when its entry changes.
private struct UnderlineStroke: View {
    let entry: UnderlineEntry
    let color: Color
    let onUndrawn: () -> Void

    @State private var progress: CGFloat = 0
    @Environment(\.accessibilityReduceMotion) private var reduceMotion

    private static let opacity = 0.85
    private static let fade = Animation.easeInOut(duration: 0.2)

    var body: some View {
        SquiggleShape(band: entry.band)
            .trim(from: 0, to: reduceMotion ? 1 : progress)
            .stroke(
                color.opacity(Self.opacity),
                style: StrokeStyle(
                    lineWidth: entry.band.thickness,
                    lineCap: .round, lineJoin: .round
                )
            )
            .opacity(reduceMotion ? Double(progress) : 1)
            .frame(width: entry.band.rect.width, height: entry.band.rect.height)
            .position(x: entry.band.rect.midX, y: entry.band.rect.midY)
            .onAppear { animate(to: entry.visible, step: entry.step) }
            .onChange(of: entry) { old, new in
                guard old.visible != new.visible else { return }
                animate(to: new.visible, step: new.step)
            }
    }

    private func animate(to visible: Bool, step: UnderlineSequence.Step) {
        let animation = reduceMotion
            ? Self.fade
            : Self.animation(step.curve, duration: step.duration).delay(step.delay)
        withAnimation(animation, completionCriteria: .logicallyComplete) {
            progress = visible ? 1 : 0
        } completion: {
            if !visible { onUndrawn() }
        }
    }

    /// The curves keep the pen's speed continuous from line to line: the
    /// eased ends are quadratic, reaching or leaving exactly twice their
    /// average speed, which is the speed of the lines in between.
    private static func animation(_ curve: UnderlineSequence.Curve, duration: Double) -> Animation {
        switch curve {
        case .easeInOut: .timingCurve(0.65, 0, 0.35, 1, duration: duration)
        case .easeIn: .timingCurve(1.0 / 3, 0, 2.0 / 3, 1.0 / 3, duration: duration)
        case .linear: .linear(duration: duration)
        case .easeOut: .timingCurve(1.0 / 3, 2.0 / 3, 2.0 / 3, 1, duration: duration)
        }
    }
}

/// The squiggle filling whatever frame it is given.
private struct SquiggleShape: Shape {
    let band: AreaUnderline.Band

    func path(in rect: CGRect) -> Path {
        AreaUnderline.squiggle(in: rect, band: band)
    }
}
