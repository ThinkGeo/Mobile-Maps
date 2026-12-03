// usage: appvideo <out.mp4> <width> <height> <clip1> [clip2 ...]
// Joins simulator recordings end to end, scales them to an App Preview size (aspect
// fill, centred crop), 30 fps H.264, adds the silent stereo track from silence.m4a next
// to this binary, and keeps the result under 30 s.
// Build: swiftc -O appvideo.swift -o appvideo
import AVFoundation
import Foundation

let a = CommandLine.arguments
let outURL = URL(fileURLWithPath: a[1])
let W = Double(a[2])!, H = Double(a[3])!
// A clip may be given as path[@seconds][~factor]: keep only its first seconds, and play
// it factor times slower (1.3 = 30% slower).
// path^start skips the clip's first seconds.
let inputs: [(URL, Double?, Double, Double)] = a.dropFirst(4).map { arg in
    let sp = arg.split(separator: "~", maxSplits: 1).map(String.init)
    let factor = sp.count > 1 ? Double(sp[1])! : 1
    let parts = sp[0].split(separator: "@", maxSplits: 1).map(String.init)
    let ps = parts[0].split(separator: "^", maxSplits: 1).map(String.init)
    return (URL(fileURLWithPath: ps[0]), parts.count > 1 ? Double(parts[1]) : nil, factor, ps.count > 1 ? Double(ps[1])! : 0)
}
let maxDur = CMTime(seconds: 29.8, preferredTimescale: 600)

let sem = DispatchSemaphore(value: 0)
Task {
    var step = "start"
    do {
        step = "silence"
        let silentURL = URL(fileURLWithPath: CommandLine.arguments[0]).deletingLastPathComponent().appendingPathComponent("silence.m4a")
        let comp = AVMutableComposition()
        let cv = comp.addMutableTrack(withMediaType: .video, preferredTrackID: kCMPersistentTrackID_Invalid)!
        var cursor = CMTime.zero
        var instructions: [AVMutableVideoCompositionInstruction] = []
        var keep: [AVAsset] = []   // the composition refers to these; they must outlive the export
        // Every clip is read before the composition is touched.
        var clips: [(URL, AVAssetTrack, CGSize, CMTimeRange, Double)] = []
        for (url, limit, factor, skip) in inputs {
            step = "read \(url.lastPathComponent)"
            let asset = AVURLAsset(url: url)
            keep.append(asset)
            let vt = try await asset.loadTracks(withMediaType: .video)[0]
            var range = try await vt.load(.timeRange)
            if skip > 0 { let st = CMTime(seconds: skip, preferredTimescale: 600); range = CMTimeRange(start: range.start + st, duration: range.duration - st) }
            if let limit, range.duration.seconds > limit { range = CMTimeRange(start: range.start, duration: CMTime(seconds: limit, preferredTimescale: 600)) }
            clips.append((url, vt, try await vt.load(.naturalSize), range, factor))
        }
        for (url, vt, natural, tr, factor) in clips {
            var dur = tr.duration
            if CMTimeCompare(cursor + dur, maxDur) > 0 { dur = maxDur - cursor }
            if CMTimeCompare(dur, .zero) <= 0 { break }
            step = "insert \(url.lastPathComponent)"
            try cv.insertTimeRange(CMTimeRange(start: tr.start, duration: dur), of: vt, at: cursor)
            if factor != 1 {
                let slowed = CMTimeMultiplyByFloat64(dur, multiplier: factor)
                cv.scaleTimeRange(CMTimeRange(start: cursor, duration: dur), toDuration: slowed)
                dur = slowed
            }
            let s = max(W / natural.width, H / natural.height)
            let tx = (W - natural.width * s) / 2, ty = (H - natural.height * s) / 2
            let li = AVMutableVideoCompositionLayerInstruction(assetTrack: cv)
            li.setTransform(CGAffineTransform(scaleX: s, y: s).concatenating(CGAffineTransform(translationX: tx, y: ty)), at: cursor)
            let ins = AVMutableVideoCompositionInstruction()
            ins.timeRange = CMTimeRange(start: cursor, duration: dur)
            ins.layerInstructions = [li]
            instructions.append(ins)
            cursor = cursor + dur
        }

        step = "audio"
        let silent = AVURLAsset(url: silentURL)
        keep.append(silent)
        let at = try await silent.loadTracks(withMediaType: .audio)[0]
        let ca = comp.addMutableTrack(withMediaType: .audio, preferredTrackID: kCMPersistentTrackID_Invalid)!
        let atr = try await at.load(.timeRange)
        print("cursor", cursor, "audio", atr.start, atr.duration)
        try ca.insertTimeRange(CMTimeRange(start: atr.start, duration: CMTimeMinimum(cursor, atr.duration)), of: at, at: .zero)

        let vc = AVMutableVideoComposition()
        vc.renderSize = CGSize(width: W, height: H)
        vc.frameDuration = CMTime(value: 1, timescale: 30)
        vc.instructions = instructions

        step = "export"
        try? FileManager.default.removeItem(at: outURL)
        let ex = AVAssetExportSession(asset: comp, presetName: AVAssetExportPresetHighestQuality)!
        ex.videoComposition = vc
        try await ex.export(to: outURL, as: .mp4)
        _ = keep.count
        print("ok \(Int(W))x\(Int(H)) \(String(format: "%.1f", cursor.seconds))s from \(instructions.count) clips")
    } catch {
        print("FAILED at \(step): \(error)")
    }
    sem.signal()
}
sem.wait()
