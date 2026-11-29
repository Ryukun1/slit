import CoreGraphics

/// The order and timing in which squiggles draw in and out as an Option-drag
/// changes which lines it covers.
///
/// New lines draw one after another from the top, the way you read them;
/// lines the drag leaves undraw from the bottom up. Lines that stay covered
/// are left alone.
enum UnderlineSequence {
    /// One line's turn: which line, and how long it waits before moving.
    struct Step: Equatable {
        let key: String
        let delay: Double
    }

    struct Plan: Equatable {
        let draws: [Step]
        let undraws: [Step]
    }

    /// Wait between one line starting and the next.
    static let stagger = 0.08
    /// The last line of even a long paragraph starts within this time.
    static let maxSpread = 0.48

    /// Identifies a line by where it is, so one that stays put while the drag
    /// grows is kept rather than redrawn.
    static func key(_ band: CGRect) -> String {
        "\(band.minX)|\(band.minY)|\(band.width)"
    }

    static func plan(from shown: [CGRect], to wanted: [CGRect]) -> Plan {
        let shownKeys = Set(shown.map(key))
        let wantedKeys = Set(wanted.map(key))
        let added = unique(wanted.filter { !shownKeys.contains(key($0)) })
            .sorted(by: readingOrder)
        let removed = unique(shown.filter { !wantedKeys.contains(key($0)) })
            .sorted(by: readingOrder)
            .reversed()
        return Plan(draws: steps(for: added), undraws: steps(for: Array(removed)))
    }

    private static func steps(for bands: [CGRect]) -> [Step] {
        guard bands.count > 1 else { return bands.map { Step(key: key($0), delay: 0) } }
        let gap = min(stagger, maxSpread / Double(bands.count - 1))
        return bands.enumerated().map { index, band in
            Step(key: key(band), delay: Double(index) * gap)
        }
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
