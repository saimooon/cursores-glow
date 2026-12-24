import AppKit

enum Theme {
    static let back = RGB(15, 17, 23), card = RGB(27, 30, 39), line = RGB(52, 57, 71), text = RGB(240, 242, 247)
    static let muted = RGB(160, 167, 184), paper = RGB(247, 248, 251), ink = RGB(90, 97, 112)

    static func box(_ r: NSRect, _ radius: CGFloat, fill: RGB, stroke: RGB? = nil, _ width: CGFloat = 1) {
        let p = NSBezierPath(roundedRect: r, xRadius: radius, yRadius: radius)
        fill.ns.setFill()
        p.fill()
        guard let stroke = stroke else { return }
        stroke.ns.setStroke()
        p.lineWidth = width
        p.stroke()
    }

    static func write(_ text: String, in r: NSRect, _ font: NSFont, _ color: RGB, _ align: NSTextAlignment = .center) {
        let style = NSMutableParagraphStyle()
        style.alignment = align
        style.lineBreakMode = .byTruncatingTail
        let s = NSAttributedString(string: text, attributes: [.font: font, .foregroundColor: color.ns, .paragraphStyle: style])
        let h = ceil(s.size().height)
        s.draw(in: NSRect(x: r.minX, y: r.midY - h / 2, width: r.width, height: h))
    }
}

extension RGB { var ns: NSColor { NSColor(cgColor: cg())! } }

func cursorImage(_ role: String, _ look: Look, side: CGFloat, screen: CGFloat, phase: CGFloat = 0) -> NSImage {
    NSImage(cgImage: Renderer.image(role, look, pixels: Int(side * screen), phase: phase), size: NSSize(width: side, height: side))
}

/// A button drawn by us; the keyboard and VoiceOver treat it as any other.
class DrawnButton: NSButton {
    var action_: () -> Void = {}
    var picked = false { didSet { needsDisplay = true; setAccessibilityValue(picked) } }

    init(_ name: String, radio: Bool, _ run: @escaping () -> Void) {
        super.init(frame: .zero)
        title = name
        isBordered = false
        focusRingType = .none
        action_ = run
        target = self
        action = #selector(pressed)
        setAccessibilityLabel(name)
        if radio { setAccessibilityRole(.radioButton) }
    }
    required init?(coder: NSCoder) { fatalError() }
    @objc private func pressed() { action_() }
    override var isFlipped: Bool { true }
    override func becomeFirstResponder() -> Bool { needsDisplay = true; return super.becomeFirstResponder() }
    override func resignFirstResponder() -> Bool { needsDisplay = true; return super.resignFirstResponder() }
    var focused: Bool { window?.isKeyWindow == true && window?.firstResponder === self }
    var screenScale: CGFloat { window?.backingScaleFactor ?? 2 }
}

final class StylePick: DrawnButton {
    let style: Style
    var look: Look? { didSet { needsDisplay = true } }
    init(_ s: Style, _ run: @escaping () -> Void) { style = s; super.init(s.label, radio: true, run) }
    required init?(coder: NSCoder) { fatalError() }

    override func draw(_ dirty: NSRect) {
        Theme.box(bounds.insetBy(dx: 1.5, dy: 1.5), 10, fill: Theme.card, stroke: picked ? Theme.text : Theme.line, picked || focused ? 2 : 1)
        if let look = look {
            cursorImage("Arrow", look, side: 48, screen: screenScale, phase: 0.95)
                .draw(in: NSRect(x: (bounds.width - 48) / 2, y: 9, width: 48, height: 48), from: .zero, operation: .sourceOver, fraction: 1, respectFlipped: true, hints: nil)
        }
        Theme.write(title, in: NSRect(x: 0, y: bounds.height - 31, width: bounds.width, height: 22), .systemFont(ofSize: 13), picked ? Theme.text : Theme.muted)
    }
}

final class SizePick: DrawnButton {
    let factor: CGFloat
    init(_ f: CGFloat, _ run: @escaping () -> Void) {
        factor = f
        super.init(PointerSize.label(f), radio: true, run)
        setAccessibilityLabel("Tamaño " + title)
    }
    required init?(coder: NSCoder) { fatalError() }

    override func draw(_ dirty: NSRect) {
        Theme.box(bounds.insetBy(dx: 1.5, dy: 1.5), 7, fill: Theme.card, stroke: picked ? Theme.text : Theme.line, picked || focused ? 2 : 1)
        Theme.write(title, in: bounds, .systemFont(ofSize: 12), picked ? Theme.text : Theme.muted)
    }
}

final class ColorPick: DrawnButton {
    var ink: Ink?          // nil: the "+" before a color is chosen
    let custom: Bool
    init(_ name: String, _ i: Ink?, custom: Bool = false, _ run: @escaping () -> Void) {
        ink = i
        self.custom = custom
        super.init(name, radio: true, run)
        toolTip = name
    }
    required init?(coder: NSCoder) { fatalError() }

    override func draw(_ dirty: NSRect) {
        let dot = bounds.insetBy(dx: 5.5, dy: 5.5), c = NSPoint(x: bounds.midX, y: bounds.midY)
        switch ink {
        case .rgb1, .rgb2:
            for i in 0..<60 {
                let hue = ink == .rgb1 ? CGFloat(i) / 60 : (190 + 4 * CGFloat(min(i, 59 - i))) / 360
                let p = NSBezierPath(), from = CGFloat(i) * 6 - 90
                p.move(to: c)
                p.appendArc(withCenter: c, radius: dot.width / 2, startAngle: from, endAngle: from + 7)
                p.close()
                RGB.hue(hue).ns.setFill()
                p.fill()
            }
        case .solid(let hex): RGB(hex: hex).ns.setFill(); NSBezierPath(ovalIn: dot).fill()
        case nil: Theme.card.ns.setFill(); NSBezierPath(ovalIn: dot).fill()
        }
        Theme.line.ns.setStroke()
        NSBezierPath(ovalIn: dot).stroke()
        if custom {
            let pale = ink.map { Look(style: .claro, ink: $0).luminance > 0.6 } ?? false
            let p = NSBezierPath()
            p.move(to: NSPoint(x: c.x - 6, y: c.y)); p.line(to: NSPoint(x: c.x + 6, y: c.y))
            p.move(to: NSPoint(x: c.x, y: c.y - 6)); p.line(to: NSPoint(x: c.x, y: c.y + 6))
            p.lineWidth = 2
            (pale ? NSColor.black : NSColor.white).setStroke()
            p.stroke()
        }
        if picked || focused {
            let ring = NSBezierPath(ovalIn: bounds.insetBy(dx: 1.5, dy: 1.5))
            ring.lineWidth = 2
            (picked ? Theme.text : Theme.muted).ns.setStroke()
            ring.stroke()
        }
    }
}

final class BigButton: DrawnButton {
    let primary: Bool
    init(_ name: String, primary: Bool, _ run: @escaping () -> Void) { self.primary = primary; super.init(name, radio: false, run) }
    required init?(coder: NSCoder) { fatalError() }

    override func draw(_ dirty: NSRect) {
        let fill = !isEnabled ? (primary ? Theme.line : Theme.back) : isHighlighted ? (primary ? Theme.muted : Theme.line) : (primary ? Theme.text : Theme.back)
        Theme.box(bounds.insetBy(dx: 1, dy: 1), 9, fill: fill, stroke: focused ? Theme.muted : primary ? nil : Theme.line, focused ? 2 : 1)
        Theme.write(title, in: bounds, .systemFont(ofSize: primary ? 15 : 13, weight: primary ? .semibold : .regular),
                    !isEnabled ? RGB(110, 117, 134) : primary ? Theme.back : Theme.text)
    }
}

/// The cursors macOS uses. The pointer becomes the one it is over, without installing anything.
final class Preview: NSView {
    private static let roles = [("Arrow", "Normal"), ("Hand", "Vínculo"), ("IBeam", "Texto"), ("Wait", "Ocupado"), ("AppStarting", "Trabajando"),
                                ("Help", "Ayuda"), ("No", "No disponible"), ("Crosshair", "Precisión"), ("SizeAll", "Mover"), ("SizeNS", "Alto"),
                                ("SizeWE", "Ancho"), ("SizeNWSE", "Diagonal 1"), ("SizeNESW", "Diagonal 2")]
    private static let onDark = ["Arrow", "Hand", "IBeam", "Wait", "SizeAll", "Crosshair"]
    private let light = NSRect(x: 0, y: 0, width: 528, height: 192)
    private let dark = NSRect(x: 0, y: 204, width: 528, height: 104)

    private var images = [String: NSImage](), frame_ = 0, timer: Timer?, over: String?
    var look: Look { didSet { images = [:]; frame_ = 0; restart(); needsDisplay = true; hover() } }
    var factor: CGFloat = 1 { didSet { images = [:]; needsDisplay = true; hover() } }

    init(_ look: Look) {
        self.look = look
        super.init(frame: .zero)
        setAccessibilityElement(true)
        setAccessibilityRole(.image)
        setAccessibilityLabel("Muestra de los cursores")
        restart()
    }
    required init?(coder: NSCoder) { fatalError() }
    override var isFlipped: Bool { true }

    private func restart() {
        timer?.invalidate()
        timer = Timer(timeInterval: look.turn / Double(look.frames), repeats: true) { [weak self] _ in
            guard let self = self, self.window?.occlusionState.contains(.visible) == true else { return }
            self.frame_ = (self.frame_ + 1) % self.look.frames
            self.needsDisplay = true
            if let role = self.over, self.look.moves(role) { self.hover() }
        }
        RunLoop.main.add(timer!, forMode: .common)
    }

    private var tiles: [(role: String, label: String, rect: NSRect)] {
        let w = (light.width - 12) / 7, v = dark.width / 6
        return Preview.roles.enumerated().map { i, r in (r.0, r.1, NSRect(x: 6 + CGFloat(i % 7) * w, y: 8 + CGFloat(i / 7) * 88, width: w, height: 88)) }
            + Preview.onDark.enumerated().map { i, r in (r, Preview.roles.first { $0.0 == r }!.1, NSRect(x: CGFloat(i) * v, y: dark.minY + 8, width: v, height: 88)) }
    }

    private func image(_ role: String, _ side: CGFloat) -> NSImage {
        let f = look.moves(role) ? frame_ : 0, key = "\(role)/\(f)/\(side)"
        if let ready = images[key] { return ready }
        let made = cursorImage(role, look, side: side, screen: window?.backingScaleFactor ?? 2, phase: CGFloat(f) / CGFloat(look.frames))
        images[key] = made
        return made
    }

    override func draw(_ dirty: NSRect) {
        func put(_ role: String, _ side: CGFloat, _ x: CGFloat, _ y: CGFloat) {
            image(role, side).draw(in: NSRect(x: x, y: y, width: side, height: side), from: .zero, operation: .sourceOver, fraction: 1, respectFlipped: true, hints: nil)
        }
        Theme.box(light, 14, fill: Theme.paper)
        Theme.box(dark, 14, fill: Theme.card)
        for t in tiles {
            put(t.role, 48, t.rect.midX - 24, t.rect.minY + 6)
            Theme.write(t.label, in: NSRect(x: t.rect.minX, y: t.rect.maxY - 25, width: t.rect.width, height: 20), .systemFont(ofSize: 11),
                        t.rect.minY < dark.minY ? Theme.ink : Theme.muted)
        }
        let real = NSRect(x: 0, y: dark.maxY + 12, width: bounds.width, height: bounds.height - dark.maxY - 12), side = PointerSize.base * factor
        Theme.box(real, 14, fill: Theme.card)
        Theme.write("Tamaño real", in: NSRect(x: 18, y: real.minY, width: 90, height: real.height), .systemFont(ofSize: 11), Theme.muted, .left)
        for i in 0..<4 { put(Preview.onDark[i], side, 108 + (CGFloat(i) + 0.5) * 102 - side / 2, real.midY - side / 2) }
    }

    override func updateTrackingAreas() {
        super.updateTrackingAreas()
        trackingAreas.forEach(removeTrackingArea)
        addTrackingArea(NSTrackingArea(rect: bounds, options: [.mouseMoved, .mouseEnteredAndExited, .cursorUpdate, .activeInKeyWindow], owner: self))
    }
    override func mouseMoved(with e: NSEvent) {
        let p = convert(e.locationInWindow, from: nil), now = tiles.first { $0.rect.contains(p) }?.role
        if now != over { over = now; hover() }
    }
    override func cursorUpdate(with e: NSEvent) { hover() }
    override func mouseExited(with e: NSEvent) { over = nil; NSCursor.arrow.set() }

    private func hover() {
        guard let role = over else { NSCursor.arrow.set(); return }
        let hot = Shape.of(role, look.style).hot
        NSCursor(image: image(role, PointerSize.base * factor), hotSpot: NSPoint(x: hot.x * factor, y: hot.y * factor)).set()
    }
}

final class Back: NSView {
    override var isFlipped: Bool { true }
    override func draw(_ dirty: NSRect) { Theme.back.ns.setFill(); bounds.fill() }
}

final class MainWindow: NSWindow, NSWindowDelegate {
    private var look = Look(style: .oscuro, ink: .solid(0x1A84FF)), factor: CGFloat = 1, busy = false
    private var styles = [StylePick](), colors = [ColorPick](), sizes = [SizePick]()
    private let page = Back(), preview: Preview, colorName = NSTextField(labelWithString: ""), status = NSTextField(wrappingLabelWithString: "")
    private var install: BigButton!, restore: BigButton!

    init() {
        if let s = Installer.saved { look = s.look; factor = s.scale }
        preview = Preview(look)
        super.init(contentRect: NSRect(x: 0, y: 0, width: 908, height: 610), styleMask: [.titled, .closable, .miniaturizable], backing: .buffered, defer: false)
        title = "Cursores Glow"
        appearance = NSAppearance(named: .darkAqua)
        titlebarAppearsTransparent = true
        backgroundColor = Theme.back.ns
        isReleasedWhenClosed = false
        delegate = self
        contentView = page

        label("Cursores Glow", 24, 14, 520, 32, .systemFont(ofSize: 24, weight: .semibold), Theme.text)
        label("Pasa el puntero por la muestra para probarlos antes de instalar.", 26, 50, 520, 20, .systemFont(ofSize: 13), Theme.muted)
        place(preview, 24, 82, 528, 504)

        head("Estilo", 14)
        for s in Style.allCases {
            let b = StylePick(s) { [unowned self] in self.look.style = s; self.changed() }
            place(b, 580 + CGFloat(styles.count) * 104, 42, 96, 96)
            styles.append(b)
        }
        head("Color", 154)
        place(colorName, 660, 154, 224, 20)
        colorName.font = .systemFont(ofSize: 13)
        colorName.textColor = Theme.muted.ns
        colorName.alignment = .right
        for s in Look.swatches { add(ColorPick(s.name, .solid(s.hex)) { [unowned self] in self.look.ink = .solid(s.hex); self.changed() }) }
        add(ColorPick("RGB 1", .rgb1) { [unowned self] in self.look.ink = .rgb1; self.changed() })
        add(ColorPick("RGB 2", .rgb2) { [unowned self] in self.look.ink = .rgb2; self.changed() })
        add(ColorPick("Elegir otro color", nil, custom: true) { [unowned self] in self.chooseColor() })
        if case .solid(let hex) = look.ink, !Look.swatches.contains(where: { $0.hex == hex }) { colors.last!.ink = look.ink }

        head("Tamaño", 350)
        for f in PointerSize.all {
            let b = SizePick(f) { [unowned self] in self.factor = f; self.changed() }
            place(b, 578 + CGFloat(sizes.count) * 52, 376, 48, 38)
            sizes.append(b)
        }
        install = BigButton("Instalar y usar", primary: true) { [unowned self] in self.put() }
        place(install, 580, 436, 304, 46)
        restore = BigButton("Volver al puntero de Apple", primary: false) { [unowned self] in
            self.run("Listo: volvió el puntero de Apple y no queda nada instalado.") { Installer.uninstall() }
        }
        place(restore, 580, 492, 304, 36)
        status.stringValue = Installer.settled ? "Solo cambia tu usuario. No modifica archivos del sistema."
            : "Arrastra la app a Aplicaciones para que los cursores sigan puestos al reiniciar."
        status.font = .systemFont(ofSize: 12)
        status.textColor = Theme.muted.ns
        place(status, 580, 538, 304, 52)
        changed()
        center()
    }

    private func place(_ v: NSView, _ x: CGFloat, _ y: CGFloat, _ w: CGFloat, _ h: CGFloat) {
        v.frame = NSRect(x: x, y: y, width: w, height: h)
        page.addSubview(v)
    }
    private func label(_ t: String, _ x: CGFloat, _ y: CGFloat, _ w: CGFloat, _ h: CGFloat, _ font: NSFont, _ color: RGB) {
        let l = NSTextField(labelWithString: t)
        l.font = font
        l.textColor = color.ns
        place(l, x, y, w, h)
    }
    private func head(_ t: String, _ y: CGFloat) { label(t, 580, y, 100, 20, .systemFont(ofSize: 14, weight: .semibold), Theme.text) }
    private func add(_ b: ColorPick) {
        place(b, 575 + CGFloat(colors.count % 6) * 52, 180 + CGFloat(colors.count / 6) * 52, 46, 46)
        colors.append(b)
    }

    func show(_ l: Look) { look = l; changed() }

    private func changed() {
        for b in styles { b.picked = b.style == look.style; b.look = Look(style: b.style, ink: look.ink) }
        let ready = colors.firstIndex { !$0.custom && $0.ink == look.ink } ?? colors.count - 1
        for (i, b) in colors.enumerated() { b.picked = i == ready }
        for b in sizes { b.picked = b.factor == factor }
        colorName.stringValue = look.colorName
        if preview.look != look { preview.look = look }
        if preview.factor != factor { preview.factor = factor }
        refresh()
    }

    private func chooseColor() {
        let panel = NSColorPanel.shared
        panel.showsAlpha = false
        panel.isContinuous = true
        if case .solid(let hex)? = colors.last!.ink { panel.color = RGB(hex: hex).ns }
        panel.setTarget(self)
        panel.setAction(#selector(colorChosen(_:)))
        panel.makeKeyAndOrderFront(nil)
    }
    @objc private func colorChosen(_ panel: NSColorPanel) {
        guard let c = panel.color.usingColorSpace(.sRGB) else { return }
        func byte(_ v: CGFloat) -> Int { Int((max(0, min(1, v)) * 255).rounded()) }
        let ink = Ink.solid(byte(c.redComponent) << 16 | byte(c.greenComponent) << 8 | byte(c.blueComponent))
        colors.last!.ink = ink
        look.ink = ink
        changed()
    }

    private func put() {
        let l = look, f = factor
        let end = Installer.settled ? "." : ". Para que siga puesto al reiniciar, mueve la app a Aplicaciones e instala desde ahí."
        run("Listo: ya estás usando \(l.style.label) \(l.colorName) en \(PointerSize.label(f))" + end) { try Installer.install(l, f) }
    }

    private func run(_ done: String, _ work: @escaping () throws -> Void) {
        busy = true
        refresh()
        status.stringValue = "Un momento…"
        DispatchQueue.global(qos: .userInitiated).async {
            var message = done
            do { try work() } catch { message = "No se pudo: \(error)" }
            DispatchQueue.main.async {
                self.busy = false
                self.status.stringValue = message
                self.refresh()
                NSCursor.arrow.set()
            }
        }
    }

    private func refresh() {
        install.isEnabled = !busy && CursorServer.supported
        restore.isEnabled = !busy && Installer.saved != nil
        if !CursorServer.supported { status.stringValue = "Esta versión de macOS no permite cambiar los cursores." }
        install.needsDisplay = true
        restore.needsDisplay = true
    }

    func windowShouldClose(_ sender: NSWindow) -> Bool { !busy }
    func windowWillClose(_ n: Notification) { NSApp.terminate(nil) }
    var isBusy: Bool { busy }

    /// The content as an image, for the README and the tests.
    func picture() -> NSBitmapImageRep {
        let rep = page.bitmapImageRepForCachingDisplay(in: page.bounds)!
        page.cacheDisplay(in: page.bounds, to: rep)
        return rep
    }
}

final class App: NSObject, NSApplicationDelegate {
    private var window: MainWindow!

    static func run() -> Never {
        let app = NSApplication.shared, me = App()
        app.setActivationPolicy(.regular)
        app.delegate = me
        app.mainMenu = me.menu()
        withExtendedLifetime(me) { app.run() }
        exit(0)
    }

    private func menu() -> NSMenu {
        let bar = NSMenu(), first = NSMenuItem(), second = NSMenuItem()
        let program = NSMenu(), windows = NSMenu(title: "Ventana")
        program.addItem(withTitle: "Acerca de Cursores Glow", action: #selector(NSApplication.orderFrontStandardAboutPanel(_:)), keyEquivalent: "")
        program.addItem(withTitle: "Ver el código", action: #selector(code), keyEquivalent: "").target = self
        program.addItem(.separator())
        program.addItem(withTitle: "Ocultar Cursores Glow", action: #selector(NSApplication.hide(_:)), keyEquivalent: "h")
        program.addItem(withTitle: "Salir de Cursores Glow", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q")
        windows.addItem(withTitle: "Minimizar", action: #selector(NSWindow.performMiniaturize(_:)), keyEquivalent: "m")
        windows.addItem(withTitle: "Cerrar", action: #selector(NSWindow.performClose(_:)), keyEquivalent: "w")
        first.submenu = program
        second.submenu = windows
        bar.addItem(first)
        bar.addItem(second)
        return bar
    }
    @objc private func code() { NSWorkspace.shared.open(URL(string: "https://github.com/saimooon/cursores-glow")!) }

    func applicationDidFinishLaunching(_ n: Notification) {
        window = MainWindow()
        window.makeKeyAndOrderFront(nil)
        NSApp.activate(ignoringOtherApps: true)
    }
    func applicationShouldTerminate(_ app: NSApplication) -> NSApplication.TerminateReply { window?.isBusy == true ? .terminateCancel : .terminateNow }
}
