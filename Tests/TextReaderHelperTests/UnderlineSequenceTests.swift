import CoreGraphics
import Testing
@testable import TextReaderHelper

@Suite("Underline draw order")
struct UnderlineSequenceTests {
    private static func line(_ index: Int) -> CGRect {
        CGRect(x: 100, y: 100 + CGFloat(index) * 30, width: 400, height: 4)
    }

    private static let three = (0..<3).map(line)

    @Test("New lines draw top to bottom, each a little later")
    func drawsTopFirst() {
        let plan = UnderlineSequence.plan(from: [], to: Self.three.reversed())
        #expect(plan.draws.map(\.key) == Self.three.map(UnderlineSequence.key))
        let delays = plan.draws.map(\.delay)
        #expect(delays.first == 0)
        #expect(delays == delays.sorted())
        #expect(Set(delays).count == 3)
        #expect(plan.undraws.isEmpty)
    }

    @Test("Removed lines undraw bottom to top")
    func undrawsBottomFirst() {
        let plan = UnderlineSequence.plan(from: Self.three, to: [])
        #expect(plan.undraws.map(\.key) == Self.three.reversed().map(UnderlineSequence.key))
        let delays = plan.undraws.map(\.delay)
        #expect(delays.first == 0)
        #expect(delays == delays.sorted())
        #expect(plan.draws.isEmpty)
    }

    @Test("Lines that stay put are left alone")
    func unchangedLinesSkipped() {
        let plan = UnderlineSequence.plan(from: Array(Self.three.prefix(2)), to: Self.three)
        #expect(plan.draws.map(\.key) == [UnderlineSequence.key(Self.line(2))])
        #expect(plan.draws.first?.delay == 0)
        #expect(plan.undraws.isEmpty)
    }

    @Test("A long paragraph still finishes its stagger quickly")
    func spreadIsCapped() {
        let many = (0..<40).map(Self.line)
        let plan = UnderlineSequence.plan(from: [], to: many)
        let last = plan.draws.last?.delay ?? 0
        #expect(last <= UnderlineSequence.maxSpread + 0.0001)
        #expect(last > 0)
    }
}
