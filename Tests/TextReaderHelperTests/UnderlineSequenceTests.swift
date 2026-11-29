import CoreGraphics
import Testing
@testable import TextReaderHelper

@Suite("Underline draw order")
struct UnderlineSequenceTests {
    private static func line(_ index: Int, width: CGFloat = 400) -> CGRect {
        CGRect(x: 100, y: 100 + CGFloat(index) * 30, width: width, height: 4)
    }

    private static let three = (0..<3).map { line($0) }

    /// Each line starts exactly when the one before it finishes.
    private static func isChained(_ steps: [UnderlineSequence.Step], from start: Double = 0) -> Bool {
        var clock = start
        for step in steps {
            guard abs(step.delay - clock) < 0.0001, step.duration > 0 else { return false }
            clock += step.duration
        }
        return true
    }

    @Test("New lines draw top to bottom, each starting when the last one ends")
    func drawsTopFirstChained() {
        let plan = UnderlineSequence.plan(from: [], to: Self.three.reversed())
        #expect(plan.draws.map(\.key) == Self.three.map(UnderlineSequence.key))
        #expect(Self.isChained(plan.draws))
        #expect(plan.undraws.isEmpty)
    }

    @Test("Removed lines undraw bottom to top, one after another")
    func undrawsBottomFirstChained() {
        let plan = UnderlineSequence.plan(from: Self.three, to: [])
        #expect(plan.undraws.map(\.key) == Self.three.reversed().map(UnderlineSequence.key))
        #expect(Self.isChained(plan.undraws))
        #expect(plan.draws.isEmpty)
    }

    @Test("Several lines ease in on the first, glide through, ease out on the last")
    func curvesAdaptToPosition() {
        let plan = UnderlineSequence.plan(from: [], to: (0..<4).map { Self.line($0) })
        #expect(plan.draws.map(\.curve) == [.easeIn, .linear, .linear, .easeOut])
    }

    @Test("A single line eases in and out on its own")
    func singleLineEasesBothWays() {
        let plan = UnderlineSequence.plan(from: [], to: [Self.line(0)])
        #expect(plan.draws.map(\.curve) == [.easeInOut])
    }

    @Test("The pen keeps one speed: a shorter line takes less time")
    func durationFollowsWidth() {
        let lines = [Self.line(0), Self.line(1, width: 400), Self.line(2, width: 200), Self.line(3)]
        let plan = UnderlineSequence.plan(from: [], to: lines)
        #expect(abs(plan.draws[1].duration - 2 * plan.draws[2].duration) < 0.0001)
    }

    @Test("Easing in or out takes twice as long, so speed carries over between lines")
    func easedLinesMatchSpeed() {
        let plan = UnderlineSequence.plan(from: [], to: Self.three)
        let middle = plan.draws[1].duration
        #expect(abs(plan.draws[0].duration - 2 * middle) < 0.0001)
        #expect(abs(plan.draws[2].duration - 2 * middle) < 0.0001)
    }

    @Test("Lines that stay put are left alone")
    func unchangedLinesSkipped() {
        let plan = UnderlineSequence.plan(from: Array(Self.three.prefix(2)), to: Self.three)
        #expect(plan.draws.map(\.key) == [UnderlineSequence.key(Self.line(2))])
        #expect(plan.undraws.isEmpty)
    }

    @Test("New lines wait for the pen to finish the line it is still drawing")
    func waitsForBusyPen() {
        let plan = UnderlineSequence.plan(from: [], to: [Self.line(0)], drawStart: 0.3)
        #expect(plan.draws.first?.delay == 0.3)
    }

    @Test("A long paragraph speeds the pen up to finish in time")
    func totalIsCapped() {
        let many = (0..<40).map { Self.line($0) }
        let plan = UnderlineSequence.plan(from: [], to: many)
        let end = (plan.draws.last?.delay ?? 0) + (plan.draws.last?.duration ?? 0)
        #expect(end <= UnderlineSequence.drawPace.maxTotal + 0.0001)
        #expect(Self.isChained(plan.draws))
    }
}
