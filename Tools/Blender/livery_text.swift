// B4.2: renders livery lettering (Latin + Devanagari with correct conjunct shaping) to a transparent PNG using
// CoreText and a font FILE (Noto Sans Devanagari, SIL OFL; Tools/Blender/fonts). Build-time tool only.
// usage: livery_text "<text>" <font.ttf> <pixelSize> <weight 100..900> <RRGGBB> <out.png>
import Foundation
import CoreText
import CoreGraphics
import ImageIO
import UniformTypeIdentifiers
let a = CommandLine.arguments
guard a.count >= 7 else { print("usage"); exit(2) }
let text = a[1], fontURL = URL(fileURLWithPath: a[2]), size = CGFloat(Double(a[3])!), weight = Double(a[4])!, hex = a[5], out = a[6]
guard let descs = CTFontManagerCreateFontDescriptorsFromURL(fontURL as CFURL) as? [CTFontDescriptor], let base = descs.first else { print("font"); exit(3) }
// variable font: set the weight axis ('wght' = 0x77676874)
let vdesc = CTFontDescriptorCreateCopyWithAttributes(base, [kCTFontVariationAttribute as String: [0x77676874: weight]] as CFDictionary)
let font = CTFontCreateWithFontDescriptor(vdesc, size, nil)
let v = UInt32(hex, radix: 16)!
let col = CGColor(red: CGFloat((v >> 16) & 255) / 255, green: CGFloat((v >> 8) & 255) / 255, blue: CGFloat(v & 255) / 255, alpha: 1)
let attrs: [NSAttributedString.Key: Any] = [NSAttributedString.Key(kCTFontAttributeName as String): font,
                                            NSAttributedString.Key(kCTForegroundColorAttributeName as String): col]
let line = CTLineCreateWithAttributedString(NSAttributedString(string: text, attributes: attrs))
let b = CTLineGetBoundsWithOptions(line, .useGlyphPathBounds)
let pad: CGFloat = 4
let w = Int(ceil(b.width + 2 * pad)), h = Int(ceil(b.height + 2 * pad))
let ctx = CGContext(data: nil, width: w, height: h, bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpaceCreateDeviceRGB(),
                    bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
ctx.setShouldAntialias(true)
ctx.textPosition = CGPoint(x: pad - b.minX, y: pad - b.minY)
CTLineDraw(line, ctx)
let dest = CGImageDestinationCreateWithURL(URL(fileURLWithPath: out) as CFURL, UTType.png.identifier as CFString, 1, nil)!
CGImageDestinationAddImage(dest, ctx.makeImage()!, nil); CGImageDestinationFinalize(dest)
print("\(w)x\(h)")
