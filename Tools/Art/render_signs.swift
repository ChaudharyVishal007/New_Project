// Renders station/facility sign faces with CoreText (correct Devanagari shaping).
// Usage: swift Tools/Art/render_signs.swift <outDir>
// Text sources: OSM name / name:hi tags and OSM amenity tags; "BUS STAND KANGRA" / "H.R.T.C." from public listings
// ("Bus Stand Kangra", Himachal Road Transport Corporation). Board design is an APPROXIMATION.
import AppKit
import CoreText
// Open-licence fonts (SIL OFL 1.1): Tools/Fonts/NotoSans*.ttf
for f in ["Tools/Fonts/NotoSans[wdth,wght].ttf", "Tools/Fonts/NotoSansDevanagari[wdth,wght].ttf"] {
    CTFontManagerRegisterFontsForURL(URL(fileURLWithPath: f) as CFURL, .process, nil)
}
func noto(_ deva: Bool, _ size: CGFloat) -> NSFont {
    let family = deva ? "Noto Sans Devanagari" : "Noto Sans"
    let d = NSFontDescriptor(fontAttributes: [.family: family]).addingAttributes([.traits: [NSFontDescriptor.TraitKey.weight: NSFont.Weight.bold]])
    return NSFont(descriptor: d, size: size) ?? NSFont.boldSystemFont(ofSize: size)
}

func render(_ path: String, w: Int, h: Int, bg: NSColor, lines: [(String, String, CGFloat, NSColor)]) {
    let img = NSImage(size: NSSize(width: w, height: h))
    img.lockFocus()
    bg.setFill(); NSRect(x: 0, y: 0, width: w, height: h).fill()
    NSColor.white.setStroke()
    let border = NSBezierPath(rect: NSRect(x: 10, y: 10, width: w - 20, height: h - 20)); border.lineWidth = 8; border.stroke()
    let total = lines.reduce(CGFloat(0)) { $0 + $1.2 * 1.25 }
    var y = (CGFloat(h) + total) / 2
    for (text, fontName, size, color) in lines {
        let font = noto(fontName == "deva", size)
        let para = NSMutableParagraphStyle(); para.alignment = .center
        let attr: [NSAttributedString.Key: Any] = [.font: font, .foregroundColor: color, .paragraphStyle: para]
        y -= size * 1.25
        (text as NSString).draw(in: NSRect(x: 0, y: y, width: CGFloat(w), height: size * 1.25), withAttributes: attr)
    }
    img.unlockFocus()
    let rep = NSBitmapImageRep(data: img.tiffRepresentation!)!
    try! rep.representation(using: .png, properties: [:])!.write(to: URL(fileURLWithPath: path))
}
let out = CommandLine.arguments.count > 1 ? CommandLine.arguments[1] : "."
let green = NSColor(calibratedRed: 0.05, green: 0.33, blue: 0.2, alpha: 1)
let blue = NSColor(calibratedRed: 0.08, green: 0.27, blue: 0.6, alpha: 1)
render(out + "/sign_kangra_bus_stand.png", w: 2048, h: 512, bg: green, lines: [
    ("बस अड्डा कांगड़ा", "deva", 150, .white),
    ("BUS STAND KANGRA", "latin", 120, .white),
    ("H.R.T.C.", "latin", 60, NSColor(calibratedRed: 1, green: 0.85, blue: 0.3, alpha: 1))])
render(out + "/sign_dharamshala_isbt.png", w: 2048, h: 512, bg: green, lines: [
    ("धर्मशाला", "deva", 150, .white),
    ("DHARAMSHALA ISBT BUS STAND", "latin", 110, .white),
    ("H.R.T.C.", "latin", 60, NSColor(calibratedRed: 1, green: 0.85, blue: 0.3, alpha: 1))])
render(out + "/sign_toilets.png", w: 512, h: 256, bg: blue, lines: [("शौचालय", "deva", 70, .white), ("TOILETS", "latin", 64, .white)])
render(out + "/sign_bath.png", w: 512, h: 256, bg: blue, lines: [("स्नानघर", "deva", 70, .white), ("BATH", "latin", 64, .white)])
render(out + "/sign_water.png", w: 512, h: 256, bg: blue, lines: [("पेयजल", "deva", 70, .white), ("DRINKING WATER", "latin", 52, .white)])
print("signs written")
