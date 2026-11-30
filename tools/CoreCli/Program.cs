// usage:
//   CoreCli filter <file> <DVD|BluRay> <NTSC|PAL> <Aspect4x3|Aspect16x9> <Pad|Crop|Stretch> <Auto|Interlaced|Progressive> <denoise 0/1> <sharpen 0/1> <interlacedOut 0/1> [Auto|Film23976]
//      prints the ffmpeg filter graph the app would use, then the output frame rate
//   CoreCli <outdir> <label> <DVD|BluRay> <NTSC|PAL> <Aspect4x3|Aspect16x9> <Auto|Film23976> <file1> <file2>
//      runs the whole conversion (no ISO / burning) - handy for testing on Linux/macOS
using System; using System.Threading; using VideoDiscMaker.Core;
class NoBackend : IDiscBackend {
  public void MakeIso(string f, string i, string l, bool b, Action<double> p, CancellationToken c) => throw new Exception("n/a");
  public void Burn(string i, string r, Action<string> l, Action<double> p, CancellationToken c) => throw new Exception("n/a");
}
static class P { static void Main(string[] a) {
  if (a[0] == "filter") {
    var t0 = new Tools(); t0.Locate();
    var st = new JobSettings { Disc = Enum.Parse<DiscType>(a[2]), Standard = Enum.Parse<TvStandard>(a[3]), Aspect = Enum.Parse<AspectMode>(a[4]),
      Fit = Enum.Parse<FitMode>(a[5]), SourceInterlace = Enum.Parse<InterlaceMode>(a[6]), Denoise = a[7]=="1", Sharpen = a[8]=="1", InterlacedOutput = a[9]=="1" };
    if (a.Length > 10) st.Rate = Enum.Parse<RateMode>(a[10]);
    var pi = Probe.Run(t0, a[1], CancellationToken.None); var fmt = OutputFormat.From(st);
    Console.WriteLine(Pipeline.BuildVideoFilter(pi, st, fmt)); Console.WriteLine(fmt.FrameRate); return; }
  var t = new Tools(); t.Locate(); Console.WriteLine($"ffmpeg={t.FFmpeg} dvdauthor={t.DvdAuthor}");
  var s = new JobSettings { OutputFolder = a[0], DiscLabel = a[1], MakeIso = false, KeepTempFiles = true,
    Disc = Enum.Parse<DiscType>(a[2]), Standard = Enum.Parse<TvStandard>(a[3]), Aspect = Enum.Parse<AspectMode>(a[4]),
    Denoise = true, Sharpen = true, ChapterMinutes = 1, X264Preset = "ultrafast" };
  if (a.Length > 5) s.Rate = Enum.Parse<RateMode>(a[5]);
  s.InputFiles.Add(a[a.Length-2]); s.InputFiles.Add(a[a.Length-1]);
  var p = new Pipeline(t, s, new NoBackend()); p.Log = Console.WriteLine;
  int last=-1; p.Progress = (f, m) => { int pc=(int)(f*100); if (pc/10!=last/10){ last=pc; Console.WriteLine($"[{pc}%] {m}"); } };
  try { Console.WriteLine("RESULT " + p.Run(CancellationToken.None)); }
  catch (Exception e) { Console.WriteLine("ERROR " + e.Message); }
}}
