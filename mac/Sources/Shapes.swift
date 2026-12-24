import Foundation
import CoreGraphics
import JavaScriptCore

/// The shapes come from docs/glow-shapes.js, the file the Windows program generates and the web page uses too.
struct Shape {
    struct Part { let kind: Int, width: CGFloat, path: CGPath } // kind: 0 body, 1 facet, 2 detail; width 0 = filled
    let hot: CGPoint
    let parts: [Part]
    let ring: (center: CGPoint, radius: CGFloat, width: CGFloat)?
    let contour: [[CGPoint]]

    static func of(_ role: String, _ style: Style) -> Shape { all[style == .gamer ? "angular" : "round"]![role]! }

    private static let all: [String: [String: Shape]] = {
        guard let url = Bundle.main.url(forResource: "glow-shapes", withExtension: "js"),
              let source = try? String(contentsOf: url, encoding: .utf8),
              let js = JSContext() else { fatalError("Falta glow-shapes.js") }
        js.evaluateScript("var self = {};" + source)
        let sets = js.evaluateScript("self.GLOW_SHAPES")!.toDictionary() as! [String: [String: [String: Any]]]
        return sets.mapValues { $0.mapValues(Shape.init) }
    }()

    private init(_ d: [String: Any]) {
        func points(_ v: Any) -> [CGPoint] {
            let n = (v as! [NSNumber]).map { CGFloat(truncating: $0) / 100 }
            return stride(from: 0, to: n.count - 1, by: 2).map { CGPoint(x: n[$0], y: n[$0 + 1]) }
        }
        hot = points(d["h"]!)[0]
        parts = (d["p"] as! [[Any]]).map { p in
            let path = CGMutablePath()
            path.addLines(between: points(p[3]))
            if (p[2] as! NSNumber).intValue == 1 { path.closeSubpath() }
            return Part(kind: (p[0] as! NSNumber).intValue, width: CGFloat(truncating: p[1] as! NSNumber) / 100, path: path)
        }
        ring = (d["s"] as? [NSNumber]).map { s in
            let v = s.map { CGFloat(truncating: $0) / 100 }
            return (CGPoint(x: v[0], y: v[1]), v[2], v[3])
        }
        contour = (d["c"] as? [Any])?.map(points) ?? []
    }
}
