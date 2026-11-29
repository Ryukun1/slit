import SwiftUI

/// Where the mark under one line sits, and its squiggly shape.
enum AreaUnderline {
    /// Space between the bottom of the text and the top of the wave.
    static let gap: CGFloat = 1.5
    static let thickness: CGFloat = 1.5
    /// How far the wave rises above and dips below its centre line.
    static let amplitude: CGFloat = 1.25
    /// Length of one full up-and-down of the wave.
    static let wavelength: CGFloat = 10

    /// The band the squiggle is drawn in: as wide as the text, just below it,
    /// and tall enough for the wave plus its stroke.
    static func rect(under line: CGRect) -> CGRect {
        CGRect(
            x: line.minX, y: line.maxY + gap,
            width: line.width, height: amplitude * 2 + thickness
        )
    }

    /// A wave across `band`, from its left edge to its right edge.
    ///
    /// The number of half-waves is rounded so the wave always ends exactly at
    /// the right edge, and is at least two so even a tiny line rises and falls.
    static func squiggle(in band: CGRect) -> Path {
        let halfWaves = max(2, Int((band.width / (wavelength / 2)).rounded()))
        let step = band.width / CGFloat(halfWaves)
        // A quadratic curve peaks halfway to its control point, so the control
        // sits at twice the amplitude.
        let reach = amplitude * 2

        return Path { path in
            path.move(to: CGPoint(x: band.minX, y: band.midY))
            for index in 0..<halfWaves {
                let startX = band.minX + CGFloat(index) * step
                let direction: CGFloat = index.isMultiple(of: 2) ? -1 : 1
                path.addQuadCurve(
                    to: CGPoint(x: startX + step, y: band.midY),
                    control: CGPoint(x: startX + step / 2, y: band.midY + direction * reach)
                )
            }
        }
    }
}

/// Underlines the lines an Option-drag would select, as the drag moves.
///
/// A thin squiggle under each line shows exactly which text would be taken
/// without boxing it in or tinting it: the dragged rectangle is only a
/// gesture, and what gets selected is the lines whose centre it covers.
///
/// Squiggles draw in one line after another from the top, left to right,
/// and undraw from the bottom line up, right to left, on soft ease-in-out
/// curves. `UnderlineSequence` decides the order and delays.
struct AreaUnderlines: View {
    /// The lines' frames in the overlay's coordinates.
    let lines: [CGRect]
    var color: Color = .gray

    /// Every squiggle on screen, including ones still undrawing.
    @State private var entries: [UnderlineEntry] = []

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
        let bands = newLines.map(AreaUnderline.rect(under:))
        let shown = entries.filter(\.visible).map(\.band)
        let plan = UnderlineSequence.plan(from: shown, to: bands)
        let bandsByKey = Dictionary(bands.map { (UnderlineSequence.key($0), $0) },
                                    uniquingKeysWith: { first, _ in first })

        var next = entries
        for step in plan.undraws {
            if let index = next.firstIndex(where: { $0.id == step.key }) {
                next[index] = next[index].with(visible: false, delay: step.delay)
            }
        }
        for step in plan.draws {
            if let index = next.firstIndex(where: { $0.id == step.key }) {
                // Caught while undrawing: draw it back from where it is.
                next[index] = next[index].with(visible: true, delay: step.delay)
            } else if let band = bandsByKey[step.key] {
                next.append(UnderlineEntry(band: band, visible: true, delay: step.delay))
            }
        }
        entries = next
    }

    /// Drop a squiggle once it has fully undrawn, unless the drag came back
    /// to its line meanwhile.
    private func finishUndraw(_ key: String) {
        entries = entries.filter { $0.id != key || $0.visible }
    }
}

/// One squiggle's place in the sequence.
private struct UnderlineEntry: Identifiable, Equatable {
    let band: CGRect
    /// Whether it should be drawn in (true) or out (false).
    let visible: Bool
    /// How long it waits for the lines before it to start.
    let delay: Double

    var id: String { UnderlineSequence.key(band) }

    func with(visible: Bool, delay: Double) -> UnderlineEntry {
        UnderlineEntry(band: band, visible: visible, delay: delay)
    }
}

/// A single squiggle that draws itself in or out when its entry changes.
private struct UnderlineStroke: View {
    let entry: UnderlineEntry
    let color: Color
    let onUndrawn: () -> Void

    @State private var progress: CGFloat = 0
    @Environment(\.accessibilityReduceMotion) private var reduceMotion

    private enum Style {
        static let opacity = 0.85
        /// Slow start, slow finish: the pen eases onto and off the line.
        static let draw = Animation.timingCurve(0.65, 0, 0.35, 1, duration: 0.6)
        static let undraw = Animation.timingCurve(0.65, 0, 0.35, 1, duration: 0.4)
        static let fade = Animation.easeInOut(duration: 0.2)
    }

    var body: some View {
        SquiggleShape()
            .trim(from: 0, to: reduceMotion ? 1 : progress)
            .stroke(
                color.opacity(Style.opacity),
                style: StrokeStyle(
                    lineWidth: AreaUnderline.thickness,
                    lineCap: .round, lineJoin: .round
                )
            )
            .opacity(reduceMotion ? Double(progress) : 1)
            .frame(width: entry.band.width, height: entry.band.height)
            .position(x: entry.band.midX, y: entry.band.midY)
            .onAppear { animate(to: entry.visible, after: entry.delay) }
            .onChange(of: entry) { old, new in
                guard old.visible != new.visible else { return }
                animate(to: new.visible, after: new.delay)
            }
    }

    private func animate(to visible: Bool, after delay: Double) {
        let animation = reduceMotion
            ? Style.fade
            : (visible ? Style.draw : Style.undraw).delay(delay)
        withAnimation(animation, completionCriteria: .logicallyComplete) {
            progress = visible ? 1 : 0
        } completion: {
            if !visible { onUndrawn() }
        }
    }
}

/// The squiggle filling whatever frame it is given.
private struct SquiggleShape: Shape {
    func path(in rect: CGRect) -> Path {
        AreaUnderline.squiggle(in: rect)
    }
}
