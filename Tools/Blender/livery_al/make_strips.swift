// Draws the green sun strips "Himachal" / "Parivahan" (Hindi, shaped by CoreText) with the OFL font Noto Sans Devanagari.
// swift Tools/Blender/livery_al/make_strips.swift     (run from the project root)
import AppKit
let url = URL(fileURLWithPath: "Tools/Blender/fonts/NotoSansDevanagari.ttf") as CFURL
let base = (CTFontManagerCreateFontDescriptorsFromURL(url) as! [CTFontDescriptor])[0]
let desc = CTFontDescriptorCreateCopyWithAttributes(base, [kCTFontVariationAttribute: [2003265652: 700]] as CFDictionary)   // 'wght' = 700
let font = CTFontCreateWithFontDescriptor(desc, 122, nil)
for (word, file) in [("हिमाचल", "strip_left"), ("परिवहन", "strip_right")] {
    let w = 1024, h = 160
    let rep = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: w, pixelsHigh: h, bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
    let c = NSGraphicsContext(bitmapImageRep: rep)!.cgContext
    c.setFillColor(CGColor(red: 0.05, green: 0.36, blue: 0.29, alpha: 1)); c.fill(CGRect(x: 0, y: 0, width: w, height: h))
    c.setFillColor(CGColor(red: 0.80, green: 0.36, blue: 0.12, alpha: 1)); c.fill(CGRect(x: 0, y: 0, width: w, height: 9))
    let s = NSAttributedString(string: word, attributes: [NSAttributedString.Key(kCTFontAttributeName as String): font, NSAttributedString.Key(kCTForegroundColorAttributeName as String): CGColor(red: 0.95, green: 0.96, blue: 0.94, alpha: 1)])
    let line = CTLineCreateWithAttributedString(s); let b = CTLineGetImageBounds(line, c); let k = 122 / b.height, kx = 700 / b.width
    c.translateBy(x: CGFloat(w) / 2 - b.midX * kx, y: 82 - b.midY * k); c.scaleBy(x: kx, y: k); c.textPosition = .zero; CTLineDraw(line, c)
    try! rep.representation(using: .png, properties: [:])!.write(to: URL(fileURLWithPath: "Tools/Blender/livery_al/\(file).png"))
}
