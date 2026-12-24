import AppKit

// Pruebas [CARPETA]: draws, installs in the real window server, reads back and restores. Leaves images in CARPETA.
// Pruebas icono CARPETA.iconset | puestos ESTILO COLOR TAMAÑO | sacar | originales
// Pruebas pantalla CARPETA NOMBRE: what is really on the screen, with a window that asks for three cursors
setvbuf(stdout, nil, _IONBF, 0)
var failed = 0
func check(_ ok: Bool, _ what: String) { print((ok ? "ok     " : "FALLA  ") + what); if !ok { failed += 1 } }

func save(_ image: CGImage, _ path: String) {
    try! NSBitmapImageRep(cgImage: image).representation(using: .png, properties: [:])!.write(to: URL(fileURLWithPath: path))
}

func pixels(_ image: CGImage) -> [UInt8] {
    var out = [UInt8](repeating: 0, count: image.width * image.height * 4)
    out.withUnsafeMutableBytes {
        CGContext(data: $0.baseAddress, width: image.width, height: image.height, bitsPerComponent: 8, bytesPerRow: image.width * 4, space: CGColorSpace(name: CGColorSpace.sRGB)!,
                  bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue | CGBitmapInfo.byteOrder32Little.rawValue)!
            .draw(image, in: CGRect(x: 0, y: 0, width: image.width, height: image.height))
    }
    return out
}

/// Mean difference per channel, 0...255; nil when the sizes differ.
func distance(_ a: CGImage, _ b: CGImage) -> Double? {
    guard a.width == b.width, a.height == b.height else { return nil }
    let x = pixels(a), y = pixels(b)
    var sum = 0
    for i in 0..<x.count { sum += abs(Int(x[i]) - Int(y[i])) }
    return Double(sum) / Double(x.count)
}

func same(_ a: CursorServer.Cursor?, _ b: CursorServer.Cursor?) -> String? {
    guard let a = a, let b = b else { return a == nil && b == nil ? nil : "falta" }
    if abs(a.size.width - b.size.width) > 0.01 || a.frames != b.frames || abs(a.hot.x - b.hot.x) > 1 || abs(a.hot.y - b.hot.y) > 1 {
        return "\(a.size) \(a.frames) \(a.hot) / \(b.size) \(b.frames) \(b.hot)"
    }
    for image in a.images {
        guard let other = b.images.first(where: { $0.width == image.width }) else { return "sin imagen de \(image.width) px" }
        guard let d = distance(image, other), d < 1.5 else { return "píxeles distintos en \(image.width)" }
    }
    return nil
}

func applied(_ look: Look, _ scale: CGFloat) -> [String] {
    var built = [String: CursorServer.Cursor]()
    return CursorServer.names.compactMap { name, role in
        if name.hasPrefix("com.apple.coregraphics") && !CursorServer.exists(name) { return nil }
        if built[role] == nil { built[role] = CursorServer.build(role, look, scale) }
        return same(built[role], CursorServer.read(name)).map { "\(name): \($0)" }
    }
}

let options = Array(CommandLine.arguments.dropFirst())
let version = ProcessInfo.processInfo.operatingSystemVersionString

if options.first == "icono" {
    let dir = options[1]
    try! FileManager.default.createDirectory(atPath: dir, withIntermediateDirectories: true)
    for side in [16, 32, 128, 256, 512] {
        for k in [1, 2] {
            let n = side * k, s = CGFloat(n)
            let c = CGContext(data: nil, width: n, height: n, bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
            let box = CGRect(x: s * 0.098, y: s * 0.098, width: s * 0.804, height: s * 0.804)
            c.addPath(CGPath(roundedRect: box, cornerWidth: s * 0.18, cornerHeight: s * 0.18, transform: nil))
            c.clip()
            c.drawLinearGradient(CGGradient(colorsSpace: nil, colors: [RGB(34, 38, 52).cg(), RGB(9, 10, 15).cg()] as CFArray, locations: [0, 1])!,
                                 start: CGPoint(x: 0, y: s * 0.9), end: CGPoint(x: 0, y: s * 0.1), options: [])
            let arrow = Renderer.image("Arrow", Look(style: .gamer, ink: .rgb1), pixels: n, phase: 0.95)
            c.draw(arrow, in: CGRect(x: s * 0.133, y: s * 0.075, width: s * 0.8, height: s * 0.8))
            save(c.makeImage()!, "\(dir)/icon_\(side)x\(side)\(k == 2 ? "@2x" : "").png")
        }
    }
    exit(0)
}
if options.first == "puestos" {
    let bad = applied(Look.parse(options[1], options[2])!, PointerSize.parse(options[3])!)
    bad.forEach { print("  " + $0) }
    print(bad.isEmpty ? "puestos" : "NO puestos (\(bad.count))")
    exit(bad.isEmpty ? 0 : 1)
}
if options.first == "flecha" { // the pointer on the screen now is our arrow, not the last cursor registered
    let ours = CursorServer.build("Arrow", Look.parse(options[1], options[2])!, PointerSize.parse(options[3])!), seen = NSCursor.currentSystem
    print("puntero ahora: \(seen.map { "\($0.image.size) \($0.hotSpot)" } ?? "?"), flecha: \(ours.size) \(ours.hot)")
    guard let s = seen, s.image.size == ours.size, abs(s.hotSpot.x - ours.hot.x) <= 1, abs(s.hotSpot.y - ours.hot.y) <= 1 else { print("NO es la flecha"); exit(1) }
    exit(0)
}
if options.first == "sacar" { CursorServer.restore(); exit(0) }
if options.first == "originales" {
    let ours = CursorServer.names.filter { CursorServer.exists("cl.simonandaur.cursoresglow." + $0.name) }
    print(ours.isEmpty ? "originales" : "quedan \(ours.count) respaldos")
    exit(ours.isEmpty ? 0 : 1)
}

if options.first == "pulsar" { // clicks on the open window at the given points of its content
    let all = CGWindowListCopyWindowInfo([.optionOnScreenOnly], kCGNullWindowID) as! [[String: Any]]
    let ours = all.compactMap { w -> CGRect? in
        guard let owner = w[kCGWindowOwnerName as String] as? String, owner.contains("Cursores"), let b = w[kCGWindowBounds as String] else { return nil }
        return CGRect(dictionaryRepresentation: b as! CFDictionary)
    }.filter { $0.width == 908 }
    guard let r = ours.first else { print("la ventana NO está abierta"); exit(1) }
    print("ventana abierta en \(r)")
    for point in options.dropFirst() {
        let v = point.split(separator: ",").map { CGFloat(Double($0)!) }, p = CGPoint(x: r.minX + v[0], y: r.maxY - 610 + v[1])
        for type in [CGEventType.mouseMoved, .leftMouseDown, .leftMouseUp] {
            CGEvent(mouseEventSource: nil, mouseType: type, mouseCursorPosition: p, mouseButton: .left)!.post(tap: .cghidEventTap)
            usleep(150_000)
        }
        usleep(400_000)
    }
    exit(0)
}
if options.first == "pantalla" {
    final class Zones: NSView {
        // The last one is animated by Apple too: a control for how the capture shows animations.
        let busy = NSCursor.perform(Selector(("busyButClickableCursor")))?.takeUnretainedValue() as? NSCursor
        lazy var cursors: [NSCursor] = [.arrow, .pointingHand, .iBeam, .resizeLeftRight, .crosshair, .openHand, busy ?? .arrow]
        override func resetCursorRects() {
            for (i, c) in cursors.enumerated() { addCursorRect(NSRect(x: CGFloat(i) * 100, y: 0, width: 100, height: 200), cursor: c) }
        }
        override func draw(_ r: NSRect) { NSColor(white: 0.55, alpha: 1).setFill(); r.fill() }
    }
    let shots = options[1] + "/" + options[2]
    func shoot(_ name: String) {
        let p = Process()
        p.executableURL = URL(fileURLWithPath: "/usr/sbin/screencapture")
        p.arguments = ["-C", "-x", "\(shots)-\(name).png"]
        try? p.run()
        p.waitUntilExit()
    }
    func wait(_ s: Double) { RunLoop.main.run(until: Date().addingTimeInterval(s)) }
    shoot("sin-mover")
    let app = NSApplication.shared
    app.setActivationPolicy(.regular)
    app.finishLaunching()
    let top = NSScreen.main!.frame.height
    let w = NSWindow(contentRect: NSRect(x: 200, y: top - 400, width: 700, height: 200), styleMask: [.titled], backing: .buffered, defer: false)
    w.contentView = Zones()
    w.level = .floating
    w.makeKeyAndOrderFront(nil)
    app.activate(ignoringOtherApps: true)
    func pump(_ s: Double) {
        let end = Date().addingTimeInterval(s)
        while Date() < end { if let e = app.nextEvent(matching: .any, until: Date().addingTimeInterval(0.05), inMode: .default, dequeue: true) { app.sendEvent(e) } }
    }
    pump(1)
    print("control de eventos: \(CGPreflightPostEventAccess())")
    for (i, name) in ["flecha", "mano", "texto", "ancho", "cruz", "mover", "trabajando"].enumerated() {
        for step in 0..<6 {
            let p = CGPoint(x: 230 + CGFloat(i) * 100 + CGFloat(step) * 3, y: 300)
            CGWarpMouseCursorPosition(p)
            CGEvent(mouseEventSource: nil, mouseType: .mouseMoved, mouseCursorPosition: p, mouseButton: .left)?.post(tap: .cghidEventTap)
            pump(0.05)
        }
        pump(0.3)
        let seen = NSCursor.currentSystem
        print("\(name): en pantalla \(seen.map { "\($0.image.size) punta \($0.hotSpot) imágenes \($0.image.representations.map { "\($0.pixelsWide)x\($0.pixelsHigh)" })" } ?? "?")")
        shoot(name)
    }
    exit(0)
}

let out = options.first ?? NSTemporaryDirectory()
print("macOS \(version)")
let inks: [(String, Ink)] = [("rojo", .solid(0xFF2D3F)), ("negro", .solid(0x15171C)), ("rgb1", .rgb1), ("rgb2", .rgb2)]
let roles = Array(Set(CursorServer.names.map { $0.role })).sorted()

// Texts
check(Look.parse("gamer", "indigo")?.colorName == "Índigo", "color por nombre, sin tilde")
check(Look.parse("CLARO", "#12ab34")?.code == "12AB34", "color hexadecimal")
check(Look.parse("oscuro", "arcoiris")?.ink == .rgb1 && Look.parse("claro", "RGB 2")?.ink == .rgb2, "RGB 1 y RGB 2")
check(Look.parse("nada", "rojo") == nil && Look.parse("claro", "x") == nil, "rechaza lo desconocido")
check(PointerSize.parse("1,75") == 1.75 && PointerSize.parse("2.5") == 2.5 && PointerSize.parse("9") == nil, "tamaño por texto")

// Drawing
var clipped = [String](), empty = [String]()
for style in Style.allCases {
    for (name, ink) in inks {
        for role in roles {
            let px = pixels(Renderer.image(role, Look(style: style, ink: ink), pixels: 64, phase: 0.3))
            let solid = stride(from: 3, to: px.count, by: 4).filter { px[$0] > 200 }.count
            if solid < 80 { empty.append("\(style) \(name) \(role)") }
            for i in 0..<64 where [i, 63 * 64 + i, i * 64, i * 64 + 63].contains(where: { px[$0 * 4 + 3] > 200 }) { clipped.append("\(style) \(name) \(role)"); break }
        }
    }
}
check(empty.isEmpty, "todos los cursores se dibujan \(empty)")
check(clipped.isEmpty, "ninguno queda cortado \(clipped)")

func sheet() -> CGImage {
    let cell = 96, rows = Style.allCases.flatMap { s in inks.map { Look(style: s, ink: $0.1) } }
    let c = CGContext(data: nil, width: cell * roles.count, height: cell * rows.count, bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
    for (y, look) in rows.enumerated() {
        for (x, role) in roles.enumerated() {
            let r = CGRect(x: x * cell, y: (rows.count - 1 - y) * cell, width: cell, height: cell)
            c.setFillColor((x % 2 == 0 ? Theme.paper : Theme.card).cg())
            c.fill(r)
            c.draw(Renderer.image(role, look, pixels: 96, phase: 0.95), in: r)
        }
    }
    return c.makeImage()!
}
save(sheet(), out + "/cursores.png")

// The real window server
check(CursorServer.supported, "macOS tiene las funciones de cursores")
guard CursorServer.supported else { exit(1) }
func snapshot() -> [String: CursorServer.Cursor] {
    var all = [String: CursorServer.Cursor]()
    for (name, _) in CursorServer.names { all[name] = CursorServer.read(name) }
    return all
}
let before = snapshot()
for (name, role) in CursorServer.names {
    print("       \(name) -> \(role): " + (before[name].map { "\($0.size.width)x\($0.size.height), \($0.frames) cuadros, \($0.images.map { $0.width })" } ?? "no está"))
}
check(before["com.apple.coregraphics.Arrow"] != nil, "se leen los cursores de Apple")
for (look, scale) in Style.allCases.flatMap({ s in inks.map { (Look(style: s, ink: $0.1), CGFloat(1)) } }) + PointerSize.all.dropFirst().map({ (Look(style: .gamer, ink: .rgb1), $0) }) {
    let start = Date()
    do {
        try CursorServer.apply(look, scale)
        let took = Date().timeIntervalSince(start), bad = applied(look, scale)
        check(bad.isEmpty, "\(look.style.label) \(look.colorName) \(PointerSize.label(scale)): macOS tiene los nuestros (\(String(format: "%.2f", took)) s) \(bad)")
    } catch { check(false, "\(look.style.label) \(look.colorName) \(PointerSize.label(scale)): \(error)") }
}
CursorServer.restore()
let after = snapshot()
let changed = CursorServer.names.compactMap { n in before[n.name].flatMap { b in b.frames > 24 ? nil : same(b, after[n.name]).map { "\(n.name): \($0)" } } }
check(changed.isEmpty, "al volver atrás quedan los de Apple \(changed)")
check(!CursorServer.names.contains { CursorServer.exists("cl.simonandaur.cursoresglow." + $0.name) }, "no quedan respaldos")

// The window
_ = NSApplication.shared
let window = MainWindow()
for (name, look) in [("ventana", Look(style: .oscuro, ink: .solid(0x1A84FF))), ("ventana-gamer", Look(style: .gamer, ink: .rgb1)), ("ventana-claro", Look(style: .claro, ink: .solid(0xFFE600)))] {
    window.show(look)
    try! window.picture().representation(using: .png, properties: [:])!.write(to: URL(fileURLWithPath: "\(out)/\(name).png"))
}
print(failed == 0 ? "Todo bien" : "\(failed) fallas")
exit(failed == 0 ? 0 : 1)
