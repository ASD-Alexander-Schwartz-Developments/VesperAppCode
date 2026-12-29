using System.Globalization;
using VesperApp.Models;
using VesperApp.Services;
using Xunit;

namespace VesperApp.Tests.Decoders;

/// <summary>
/// Three decoder faults found on 2026-12-28 while the MATLAB readers (Vesper-Binary-Parse) were written against
/// these decoders: EXG2 lead-off flags always False, the Nanotag accelerometer's 16 g range at a quarter of its
/// value, and a segment without FOOTER dropped when the file also had a closed segment.
/// </summary>
public class DecoderFixes2026_12Tests
{
    private static readonly DateTime Start = new(2026, 12, 28, 10, 0, 0);

    // ───────────────────────── EXG2 (ADS1292) lead-off flags ─────────────────────────

    [Theory]
    //          status0 status1  CH1+   CH1-   CH2+   CH2-   RLD
    [InlineData(0xC0, 0x00, false, false, false, false, false)]
    [InlineData(0xC0, 0x80, true, false, false, false, false)]
    [InlineData(0xC1, 0x00, false, true, false, false, false)]
    [InlineData(0xC2, 0x00, false, false, true, false, false)]
    [InlineData(0xC4, 0x00, false, false, false, true, false)]
    [InlineData(0xC8, 0x00, false, false, false, false, true)]
    [InlineData(0xCF, 0x80, true, true, true, true, true)]
    public void Exg2_LeadOffFlags_ComeFromTheStatusBits(byte s0, byte s1, bool p1, bool n1, bool p2, bool n2, bool rld)
    {
        byte[] record = { s0, s1, 0, 0, 0, 1, 0, 0, 2 };
        using var dir = new TempDir();
        string f = dir.File("E2026_12_28_10_00_00_000-E2026_12_28_10_00_01_000.EBN");
        using (var p = new EXG1292Parser(f, Raw.Concat(record, new byte[] { 0 }), Start, 1, 2000)) p.WriteFile();

        string[] c = File.ReadAllLines(f + ".csv")[1].Split(',');
        // Date, Time, CH1[uV], CH1+, CH1-, CH2[uV], CH2+, CH2-, RLD OFF
        Assert.Equal(new[] { p1, n1, p2, n2, rld }, new[] { c[3], c[4], c[6], c[7], c[8] }.Select(bool.Parse).ToArray());
    }

    // ───────────────────────── Nanotag accelerometer scale ─────────────────────────

    [Theory]
    [InlineData(0, 2000.0)]      // 2 g range: full scale 32768 = 2000 mg
    [InlineData(1, 4000.0)]
    [InlineData(2, 8000.0)]
    [InlineData(3, 16000.0)]     // 16 g range: it read 4000 mg before
    public void NanoAcc_HalfScaleCode_IsHalfTheRange(byte range, double fullScaleMg)
    {
        short code = 16384;                                          // half of full scale
        var ms = new MemoryStream();
        var w = new BinaryWriter(ms);
        w.Write(NanoAccParser.Header); w.Write(code); w.Write((short)-code); w.Write((short)0); w.Write(range); w.Write((ushort)0);
        w.Write((byte)0);                                            // the parser needs one byte after a record
        using var dir = new TempDir();
        string f = dir.File("NACC.2026_12_28_10_00_00_000.ABN");
        using (var p = new NanoAccParser(f, ms.ToArray(), Start, 1023, 100)) p.WriteFile();

        string[] c = File.ReadAllLines(f + ".csv")[1].Split(',');
        double[] v = c.Skip(c.Length - 3).Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        Assert.Equal(fullScaleMg / 2, v[0], 1);
        Assert.Equal(-fullScaleMg / 2, v[1], 1);
        Assert.Equal(0.0, v[2], 1);
    }

    // ───────────────────────── segments without FOOTER ─────────────────────────

    private static byte[] H(int s) => Raw.Block(BinHeader.PreambleHeader, Start.AddSeconds(s));
    private static byte[] F(int s) => Raw.Block(BinHeader.PreambleFooter, Start.AddSeconds(s));

    [Fact]
    public async Task StripSplit_UnclosedSegmentAfterAClosedOne_IsWrittenToo()
    {
        using var dir = new TempDir();
        byte[] first = { 1, 2, 3, 4 }, second = { 5, 6, 7, 8, 9, 10 };
        string raw = dir.File("7L.BIN");
        File.WriteAllBytes(raw, Raw.Concat(H(0), first, F(2), H(10), second));

        await BinaryParser.StripSplit(raw, dir.Path, 0);

        string[] files = Directory.GetFiles(dir.Path, "*.LBN").Select(Path.GetFileName).OrderBy(n => n).ToArray()!;
        Assert.Equal(new[]
        {
            "L2026_12_28_10_00_00_000-L2026_12_28_10_00_02_000.LBN",
            "L2026_12_28_10_00_10_000-0000_00_00_00_00_00.000.LBN",       // it was dropped before
        }, files);
        Assert.Equal(first, File.ReadAllBytes(dir.File(files[0])));
        Assert.Equal(second, File.ReadAllBytes(dir.File(files[1])));
    }

    [Fact]
    public async Task StripSplit_SegmentCutShortByANewHeader_KeepsItsDataUpToThatHeader()
    {
        using var dir = new TempDir();
        byte[] cut = { 1, 2, 3, 4 }, closed = { 5, 6, 7, 8 };
        string raw = dir.File("8L.BIN");
        File.WriteAllBytes(raw, Raw.Concat(Raw.FileHeader("ALS3001D", rate: 1000, bitmask: 0, 0, 0, 0, 0, uid: 1, fwid: 0x117),
                                           H(0), cut, H(20), closed, F(22)));

        await BinaryParser.StripSplit(raw, dir.Path, 0);

        string unclosed = dir.File("L2026_12_28_10_00_00_000-0000_00_00_00_00_00.000.LBN");
        Assert.Equal(cut, File.ReadAllBytes(unclosed));                       // not the bytes of the next segment
        Assert.Contains("data up to the next HEADER", File.ReadAllText(unclosed + ".txt"));
        Assert.Equal(closed, File.ReadAllBytes(dir.File("L2026_12_28_10_00_20_000-L2026_12_28_10_00_22_000.LBN")));
        Assert.Equal(2, Directory.GetFiles(dir.Path, "*.LBN").Length);
    }

    [Fact]
    public async Task StripSplit_TwoClosedSegments_AreWrittenOnceEach()
    {
        using var dir = new TempDir();
        string raw = dir.File("9L.BIN");
        File.WriteAllBytes(raw, Raw.Concat(H(0), new byte[] { 1, 2 }, F(1), H(5), new byte[] { 3, 4 }, F(6)));

        await BinaryParser.StripSplit(raw, dir.Path, 0);

        Assert.Equal(2, Directory.GetFiles(dir.Path, "*.LBN").Length);
        Assert.Empty(Directory.GetFiles(dir.Path, "*0000_00_00*"));
    }

    // ───────────────────────── GNSS snapshot with an incomplete last word (2026-12-29) ─────────────────────────

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task ExtractVesperSnap_FileCutInsideAWord_WritesTheWholeWords(int extraBytes)
    {
        using var dir = new TempDir();
        byte[] head = new byte[1024];
        byte[] start = Raw.Concat(Raw.FileHeader("GNSS", rate: 0, bitmask: 0, 0, 0, 0, 0, uid: 1, fwid: 0x117), H(0));
        Array.Copy(start, head, start.Length);
        byte[] words = { 1, 2, 3, 4, 5, 6, 7, 8 };
        string raw = dir.File("0G.BIN");
        File.WriteAllBytes(raw, Raw.Concat(head, words, Enumerable.Repeat((byte)0xEE, extraBytes).ToArray()));

        int n = await BinaryParser.ExtractVesperSnap(raw, dir.Path, TimeSpan.Zero);

        Assert.Equal(8, n);
        // the two 16-bit halves of each word exchanged; the bytes of the incomplete word are not written
        Assert.Equal(new byte[] { 3, 4, 1, 2, 7, 8, 5, 6 }, File.ReadAllBytes(dir.File("snap.2026_12_28_10_00_00_GC0.dat")));
    }

    // ───────────────────────── thermal picture named with the time of the image (2026-12-29) ─────────────────────────

    [Fact]
    public async Task ThermalPicture_IsNamedWithTheTimeOfTheImage_AndDecodingAgainReplacesIt()
    {
        using var dir = new TempDir();
        string cbn = dir.File("C2026_03_04_05_06_07_000-C2026_03_04_05_06_08_000.CBN");
        var rnd = new Random(1);
        byte[] busy = new byte[1008 + 38400]; rnd.NextBytes(busy);          // a picture that compresses badly: a long file
        File.WriteAllBytes(cbn, busy);
        await RecordingPipeline.DecodeFilesAsync(new[] { cbn });

        string png = cbn + "_2026_03_04_05_06_07.png";
        Assert.Equal(new[] { png }, Directory.GetFiles(dir.Path, "*.png"));
        long longFile = new FileInfo(png).Length;

        File.WriteAllBytes(cbn, new byte[1008 + 38400]);                    // a flat picture: a short file
        await RecordingPipeline.DecodeFilesAsync(new[] { cbn });

        Assert.Equal(new[] { png }, Directory.GetFiles(dir.Path, "*.png"));
        Assert.True(new FileInfo(png).Length < longFile);                   // replaced, not written over its start
    }

    [Fact]
    public void ThermalImageTime_ComesFromTheFileName()
    {
        Assert.Equal(new DateTime(2026, 3, 4, 5, 6, 7, 250),
                     RecordingPipeline.ThermalImageTime(Path.Combine("some", "folder", "c2026_03_04_05_06_07_250-C2026_03_04_05_06_08_000.cbn")));
    }
}
