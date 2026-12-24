import Foundation
import CoreGraphics

/// Draws a cursor with a look at any size; the same drawing as src/Renderer.cs and the web page.
enum Renderer {
    private static let space: CGFloat = 32
    private static let srgb = CGColorSpace(name: CGColorSpace.sRGB)!

    private struct Recipe {
        var neon = false, outline: CGFloat, hairline: CGFloat = 0, inner: CGFloat = 0
        var glows: [(sigma: CGFloat, gain: CGFloat)]
        var top: RGB, bottom: RGB
    }

    private static func recipe(_ style: Style) -> Recipe {
        switch style {
        case .claro: return Recipe(outline: 1.6, hairline: 0.5, inner: 0.55, glows: [(1.3, 0.75)], top: .white, bottom: RGB(236, 239, 245))
        case .oscuro: return Recipe(outline: 1.2, hairline: 0.3, glows: [(1.3, 0.75)], top: RGB(32, 35, 43), bottom: RGB(9, 10, 13))
        case .gamer: return Recipe(neon: true, outline: 0.95, glows: [(2.5, 0.95), (1.15, 1.3)], top: RGB(20, 22, 32), bottom: RGB(4, 5, 9))
        }
    }

    private enum Brush {
        case solid(CGColor)
        case gradient(CGGradient, CGPoint, CGPoint)
    }

    static func image(_ role: String, _ look: Look, pixels: Int, phase: CGFloat = 0) -> CGImage {
        let c = canvas(pixels), shape = Shape.of(role, look.style)
        look.traced ? drawTraced(c, shape, look, pixels, phase) : draw(c, shape, look, pixels, phase)
        return c.makeImage()!
    }

    /// Every frame, one under the other: how the window server takes an animation.
    static func strip(_ role: String, _ look: Look, pixels n: Int) -> (image: CGImage, frames: Int) {
        guard look.moves(role) else { return (image(role, look, pixels: n), 1) }
        let count = look.frames, c = context(n, n * count)
        for i in 0..<count {
            autoreleasepool {
                c.draw(image(role, look, pixels: n, phase: CGFloat(i) / CGFloat(count)), in: CGRect(x: 0, y: (count - 1 - i) * n, width: n, height: n))
            }
        }
        return (c.makeImage()!, count)
    }

    // MARK: drawing

    private static func draw(_ g: CGContext, _ shape: Shape, _ look: Look, _ n: Int, _ phase: CGFloat) {
        var r = recipe(look.style)
        let lum = look.luminance, angular = look.style == .gamer
        // A black accent on a dark body needs a white edge to exist at all on a dark background.
        if lum < 0.15 && look.style != .claro { r.hairline = 0.9 }
        let soft = angular && !r.neon // neon bends, it has no spikes
        let ink = accent(look, phase)
        // Between a white body and a pale accent there is no contrast: a deep shade of the accent separates them.
        var shade = RGB(38, 38, 52)
        if case .solid(let hex) = look.ink { shade = RGB(hex: hex).mixed(RGB(8, 10, 16), 0.68) }

        for glow in r.glows { halo(g, n, glow.sigma, glow.gain) { silhouette($0, shape, ink, r.outline, soft) } }
        if r.hairline > 0 {
            let edge = lum > 0.3 ? (r.inner > 0 ? shade.cg() : RGB(0, 0, 0).cg()) : RGB.white.cg()
            let alpha: CGFloat = lum > 0.3 ? (r.inner > 0 ? 0.88 : 0.47) : 0.78
            g.saveGState()
            g.setAlpha(alpha)
            g.beginTransparencyLayer(auxiliaryInfo: nil) // so it does not add up where parts cross
            silhouette(g, shape, .solid(edge), r.outline + r.hairline, soft)
            g.endTransparencyLayer()
            g.restoreGState()
        }
        silhouette(g, shape, ink, r.outline, soft)
        if r.neon && lum >= 0.15 { // a neon tube: lighter along the middle of the line
            silhouette(g, shape, .solid(RGB.white.cg(0.49)), 0.68, soft)
            silhouette(g, shape, ink, 0.27, soft)
        }
        if r.inner > 0 { silhouette(g, shape, .solid(shade.cg()), r.inner, soft) }
        let body = bodyBrush(r)
        for p in shape.parts where p.kind == 0 { fill(g, p, body, angular) }
        for p in shape.parts where p.kind != 0 && !(r.neon && p.kind == 1) {
            fill(g, p, r.inner > 0 ? .solid(shade.cg()) : ink, angular)
            if r.neon { fill(g, p, .solid(r.top.cg(0.41)), angular) }
        }
        if r.inner > 0 { spin(g, shape, .solid(shade.cg()), phase, angular, 1.1) }
        spin(g, shape, ink, phase, angular, 0)
    }

    /// RGB 1 in gamer: a light draws the edge in every color, with the strongest glow where it is drawing.
    private static func drawTraced(_ g: CGContext, _ shape: Shape, _ look: Look, _ n: Int, _ phase: CGFloat) {
        halo(g, n, 1.6, 2) { light($0, shape, phase, 1.3, solid: false, onlyHead: false) }
        halo(g, n, 2.4, 4.5) { light($0, shape, phase, 2.4, solid: false, onlyHead: true) }
        silhouette(g, shape, .solid(RGB(14, 15, 24).cg()), 0.85, false)
        let body = bodyBrush(recipe(.gamer))
        for p in shape.parts where p.kind == 0 { fill(g, p, body, true) }
        for p in shape.parts where p.kind != 0 { fill(g, p, .solid((p.kind == 1 ? RGB(46, 51, 72) : RGB(120, 128, 155)).cg()), true) }
        spin(g, shape, accent(look, 0), 2 * phase, true, 0)
        light(g, shape, phase, 1.05, solid: true, onlyHead: false)
    }

    private static func light(_ g: CGContext, _ shape: Shape, _ phase: CGFloat, _ width: CGFloat, solid: Bool, onlyHead: Bool) {
        g.setLineCap(solid ? .round : .butt)
        for line in shape.contour {
            let n = line.count
            for back in stride(from: n - 1, through: 0, by: -1) { // the head goes last, on top of everything
                let i = ((Int(phase * CGFloat(n)) - back) % n + n) % n, at = CGFloat(i) / CGFloat(n)
                let behind = (phase - at) - floor(phase - at), spark = max(0, 1 - behind / 0.12)
                if onlyHead && spark == 0 { continue }
                let power = onlyHead ? spark : 0.3 + 0.7 * pow(1 - behind, 1.1), hue = RGB.hue(at)
                g.setStrokeColor(solid ? RGB(38, 41, 60).mixed(hue, power).mixed(.white, 0.9 * spark).cg() : hue.mixed(.white, 0.25 * spark).cg(power))
                g.setLineWidth(width + (solid ? 0.8 * spark : 0))
                g.move(to: line[i])
                g.addLine(to: line[(i + 1) % n])
                g.strokePath()
            }
        }
    }

    /// A tail of short segments that thins out behind the head.
    private static func spin(_ g: CGContext, _ shape: Shape, _ brush: Brush, _ phase: CGFloat, _ angular: Bool, _ grow: CGFloat) {
        guard let ring = shape.ring else { return }
        func polar(_ t: CGFloat) -> CGPoint {
            CGPoint(x: ring.center.x + ring.radius * sin(t * 2 * .pi), y: ring.center.y - ring.radius * cos(t * 2 * .pi))
        }
        func point(_ raw: CGFloat) -> CGPoint {
            let t = raw - floor(raw)
            if !angular { return polar(t) }
            let k = t * 6, i = floor(k), a = polar(i / 6), b = polar((i + 1) / 6)
            return CGPoint(x: a.x + (b.x - a.x) * (k - i), y: a.y + (b.y - a.y) * (k - i))
        }
        for i in 0..<26 {
            let path = CGMutablePath()
            path.move(to: point(phase + 0.62 * CGFloat(i) / 26))
            path.addLine(to: point(phase + 0.62 * CGFloat(i + 1) / 26))
            stroke(g, path, brush, ring.width * (0.15 + (grow > 0 ? 0.6 : 0.75) * CGFloat(i + 1) / 26) + grow, false)
        }
    }

    // MARK: brushes and paths

    private static func accent(_ look: Look, _ phase: CGFloat) -> Brush {
        if case .solid(let hex) = look.ink { return .solid(RGB(hex: hex).cg()) }
        let period: CGFloat = look.ink == .rgb2 ? 70 : 20, steps = 60
        let at = (0...steps).map { CGFloat($0) / CGFloat(steps) }
        let colors = at.map { RGB.hue(($0 * 100 - 40) / period - phase).cg() }
        return .gradient(CGGradient(colorsSpace: srgb, colors: colors as CFArray, locations: at)!, CGPoint(x: -40, y: -40), CGPoint(x: 60, y: 60))
    }

    private static func bodyBrush(_ r: Recipe) -> Brush {
        .gradient(CGGradient(colorsSpace: srgb, colors: [r.top.cg(), r.bottom.cg()] as CFArray, locations: [0, 1])!, CGPoint(x: 0, y: -1), CGPoint(x: 0, y: 33))
    }

    private static func silhouette(_ g: CGContext, _ shape: Shape, _ brush: Brush, _ grow: CGFloat, _ angular: Bool) {
        for p in shape.parts where p.kind == 0 {
            stroke(g, p.path, brush, p.width + 2 * grow, angular)
            if p.width == 0 { paint(g, p.path, brush) }
        }
    }

    private static func fill(_ g: CGContext, _ p: Shape.Part, _ brush: Brush, _ angular: Bool) {
        if p.width == 0 { paint(g, p.path, brush) } else { stroke(g, p.path, brush, p.width, angular) }
    }

    private static func stroke(_ g: CGContext, _ path: CGPath, _ brush: Brush, _ width: CGFloat, _ angular: Bool) {
        paint(g, path.copy(strokingWithWidth: width, lineCap: angular ? .square : .round, lineJoin: angular ? .miter : .round, miterLimit: 3), brush)
    }

    private static func paint(_ g: CGContext, _ path: CGPath, _ brush: Brush) {
        g.saveGState()
        g.addPath(path)
        switch brush {
        case .solid(let color):
            g.setFillColor(color)
            g.fillPath()
        case .gradient(let gradient, let a, let b):
            g.clip()
            g.drawLinearGradient(gradient, start: a, end: b, options: [.drawsBeforeStartLocation, .drawsAfterEndLocation])
        }
        g.restoreGState()
    }

    // MARK: pixels

    /// Premultiplied BGRA, the layout the window server keeps.
    private static func context(_ w: Int, _ h: Int) -> CGContext {
        CGContext(data: nil, width: w, height: h, bitsPerComponent: 8, bytesPerRow: w * 4, space: srgb,
                  bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue | CGBitmapInfo.byteOrder32Little.rawValue)!
    }

    /// Square canvas in the 32-unit space, with y going down as in the shapes.
    private static func canvas(_ n: Int) -> CGContext {
        let c = context(n, n)
        c.translateBy(x: 0, y: CGFloat(n))
        c.scaleBy(x: CGFloat(n) / space, y: -CGFloat(n) / space)
        return c
    }

    /// The glow is soft: it is enough to work it out small and enlarge it.
    private static func halo(_ g: CGContext, _ size: Int, _ sigma: CGFloat, _ gain: CGFloat, _ paint: (CGContext) -> Void) {
        let n = min(size, 96), c = canvas(n)
        paint(c)
        c.flush()
        blur(c.data!.assumingMemoryBound(to: UInt8.self), n, Float(sigma) * Float(n) / Float(space), Float(gain))
        g.saveGState()
        g.concatenate(g.ctm.inverted())
        g.interpolationQuality = .high
        g.draw(c.makeImage()!, in: CGRect(x: 0, y: 0, width: size, height: size))
        g.restoreGState()
    }

    /// Gaussian-like blur: three box passes per axis over premultiplied pixels, then a gain.
    private static func blur(_ px: UnsafeMutablePointer<UInt8>, _ n: Int, _ sigma: Float, _ gain: Float) {
        let total = n * n * 4
        var from = UnsafeMutablePointer<Float>.allocate(capacity: total), to = UnsafeMutablePointer<Float>.allocate(capacity: total)
        defer { from.deallocate(); to.deallocate() }
        for i in 0..<total { from[i] = Float(px[i]) }
        let radius = max(0.5, ((4 * sigma * sigma + 1).squareRoot() - 1) / 2), whole = Int(radius), part = radius - Float(whole), norm = 1 / (2 * radius + 1)
        for pass in 0..<6 {
            let step = pass % 2 == 0 ? 4 : 4 * n, row = pass % 2 == 0 ? 4 * n : 4
            for y in 0..<n {
                for ch in 0..<4 {
                    let line = from + (y * row + ch), out = to + (y * row + ch)
                    func at(_ x: Int) -> Float { x < 0 || x >= n ? 0 : line[x * step] }
                    var sum: Float = 0
                    for k in -whole...whole { sum += at(k) }
                    for x in 0..<n {
                        out[x * step] = (sum + part * (at(x - whole - 1) + at(x + whole + 1))) * norm
                        sum += at(x + whole + 1) - at(x - whole)
                    }
                }
            }
            swap(&from, &to)
        }
        for i in stride(from: 0, to: total, by: 4) {
            let a = from[i + 3] * gain, k = a > 255 ? gain * 255 / a : gain, alpha = max(0, min(255, from[i + 3] * k + 0.5))
            px[i + 3] = UInt8(alpha)
            for c in 0..<3 { px[i + c] = min(px[i + 3], UInt8(max(0, min(255, from[i + c] * k + 0.5)))) }
        }
    }
}
