import CoreGraphics

/// The order and timing in which squiggles draw in and out as an Option-drag
/// changes which lines it covers.
///
/// It works like one pen: new lines draw top to bottom, each starting only
/// when the line before has reached its end; lines the drag leaves undraw
/// bottom to top the same way. The pen moves at one speed throughout, easing
/// in on the first line and out on the last, so a paragraph reads as one
/// smooth stroke rather than several jerky ones. Lines that stay are left alone.
enum UnderlineSequence {
    /// How a line's progress speeds up and slows down.
    enum Curve: Equatable {
        /// A line on its own: slow start, slow finish.
        case easeInOut
        /// The first of several: slow start, full speed at the end.
        case easeIn
        /// Lines in between: full speed throughout.
        case linear
        /// The last of several: full speed at the start, slow finish.
        case easeOut
    }

    /// One line's turn.
    struct Step: Equatable {
        let key: String
        /// Wait before this line starts.
        let delay: Double
        let duration: Double
        let curve: Curve
    }

    struct Plan: Equatable {
        let draws: [Step]
        let undraws: [Step]
    }

    /// How fast the pen goes, and limits on the time it takes.
    struct Pace {
        /// Points per second along a line at full speed.
        let speed: Double
        /// A whole selection finishes within this time; the pen speeds up for
        /// long paragraphs.
        let maxTotal: Double
        /// A single line takes at least and at most this long.
        let singleLine: ClosedRange<Double>
        /// Even a tiny line in a chain takes at least this long.
        let minLine: Double
    }

    static let drawPace = Pace(speed: 900, maxTotal: 1.8, singleLine: 0.3...0.8, minLine: 0.05)
    static let undrawPace = Pace(speed: 1500, maxTotal: 0.9, singleLine: 0.2...0.5, minLine: 0.04)

    /// An eased start or finish covers its line at half the average speed of
    /// a full-speed line, so it takes twice as long; that makes the pen reach
    /// full speed exactly where the next line picks up.
    private static let easedWeight = 2.0

    /// Identifies a line by where it is, so one that stays put while the drag
    /// grows is kept rather than redrawn.
    static func key(_ band: CGRect) -> String {
        "\(band.minX)|\(band.minY)|\(band.width)"
    }

    /// - Parameters:
    ///   - drawStart: seconds until the pen finishes lines it is still drawing.
    ///   - undrawStart: the same for lines it is still undrawing.
    static func plan(
        from shown: [CGRect], to wanted: [CGRect],
        drawStart: Double = 0, undrawStart: Double = 0
    ) -> Plan {
        let shownKeys = Set(shown.map(key))
        let wantedKeys = Set(wanted.map(key))
        let added = unique(wanted.filter { !shownKeys.contains(key($0)) })
            .sorted(by: readingOrder)
        let removed = unique(shown.filter { !wantedKeys.contains(key($0)) })
            .sorted(by: readingOrder)
            .reversed()
        return Plan(
            draws: chain(added, pace: drawPace, start: drawStart),
            undraws: chain(Array(removed), pace: undrawPace, start: undrawStart)
        )
    }

    private static func chain(_ bands: [CGRect], pace: Pace, start: Double) -> [Step] {
        guard let only = bands.first else { return [] }
        if bands.count == 1 {
            let duration = clamp(easedWeight * Double(only.width) / pace.speed, pace.singleLine)
            return [Step(key: key(only), delay: max(0, start), duration: duration, curve: .easeInOut)]
        }

        let last = bands.count - 1
        let factors = bands.indices.map { index in
            index == 0 || index == last ? easedWeight : 1
        }
        let weights = bands.indices.map { factors[$0] * Double(bands[$0].width) }
        // Minimums may take at most half the time, however many lines there are.
        let minLine = min(pace.minLine, pace.maxTotal / 2 / factors.reduce(0, +))
        let minimums = factors.map { $0 * minLine }
        // Fit the whole chain in maxTotal, after reserving tiny lines' minimums.
        let budget = max(0.01, pace.maxTotal - minimums.reduce(0, +))
        let speed = max(pace.speed, weights.reduce(0, +) / budget)

        var clock = max(0, start)
        return bands.indices.map { index in
            let curve: Curve = index == 0 ? .easeIn : (index == last ? .easeOut : .linear)
            let duration = max(minimums[index], weights[index] / speed)
            let step = Step(key: key(bands[index]), delay: clock, duration: duration, curve: curve)
            clock += duration
            return step
        }
    }

    private static func clamp(_ value: Double, _ range: ClosedRange<Double>) -> Double {
        min(range.upperBound, max(range.lowerBound, value))
    }

    /// Top to bottom, then left to right for lines side by side.
    private static func readingOrder(_ a: CGRect, _ b: CGRect) -> Bool {
        a.minY != b.minY ? a.minY < b.minY : a.minX < b.minX
    }

    private static func unique(_ bands: [CGRect]) -> [CGRect] {
        var seen = Set<String>()
        return bands.filter { seen.insert(key($0)).inserted }
    }
}
