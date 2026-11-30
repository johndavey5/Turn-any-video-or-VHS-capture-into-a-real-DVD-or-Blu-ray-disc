using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using VideoDiscMaker.Core;
using IStream = System.Runtime.InteropServices.ComTypes.IStream;

namespace VideoDiscMaker.Windows
{
    /// <summary>
    /// Uses the Image Mastering API v2 (IMAPI2) that is built into Windows to
    /// create ISO/UDF images and burn them to CD/DVD/Blu-ray recorders.
    /// </summary>
    public class ImapiBackend : IDiscBackend
    {
        public class Recorder
        {
            public string Id, Name;
            public override string ToString() => Name;
        }

        static dynamic Com(string progId)
        {
            var t = Type.GetTypeFromProgID(progId);
            if (t == null) throw new Exception("Windows disc burning (IMAPI2) is not available on this PC.");
            return Activator.CreateInstance(t);
        }

        public static List<Recorder> ListRecorders()
        {
            var list = new List<Recorder>();
            dynamic master = Com("IMAPI2.MsftDiscMaster2");
            int count = master.Count;
            for (int i = 0; i < count; i++)
            {
                string id = master[i];
                try
                {
                    dynamic rec = Com("IMAPI2.MsftDiscRecorder2");
                    rec.InitializeDiscRecorder(id);
                    string letters = "";
                    try
                    {
                        object[] paths = rec.VolumePathNames;
                        letters = string.Join(" ", paths.Select(p => p.ToString().TrimEnd('\\')));
                    }
                    catch { }
                    string name = $"{letters}  {((string)rec.VendorId).Trim()} {((string)rec.ProductId).Trim()}".Trim();
                    list.Add(new Recorder { Id = id, Name = name });
                }
                catch { }
            }
            return list;
        }

        static long FolderSize(string dir) =>
            new DirectoryInfo(dir).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length);

        public void MakeIso(string folder, string isoPath, string label, bool bluRay, Action<double> progress, CancellationToken ct)
        {
            dynamic fs = Com("IMAPI2FS.MsftFileSystemImage");
            // DVD-Video: ISO9660 + UDF 1.02 bridge. Blu-ray: UDF 2.50.
            fs.FileSystemsToCreate = bluRay ? 4 : (1 | 4);
            fs.UDFRevision = bluRay ? 0x250 : 0x102;
            fs.FreeMediaBlocks = (int)Math.Min(int.MaxValue, FolderSize(folder) / 2048 + 65536);
            fs.VolumeName = label.Length > 15 ? label.Substring(0, 15) : label;
            fs.Root.AddTree(folder, false);

            dynamic result = fs.CreateResultImage();
            IStream src = (IStream)result.ImageStream;
            long total = (long)(int)result.TotalBlocks * 2048;

            var buf = new byte[2048 * 512];
            IntPtr pRead = Marshal.AllocHGlobal(sizeof(int));
            try
            {
                using (var outFs = new FileStream(isoPath, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
                {
                    long written = 0;
                    while (true)
                    {
                        ct.ThrowIfCancellationRequested();
                        src.Read(buf, buf.Length, pRead);
                        int n = Marshal.ReadInt32(pRead);
                        if (n <= 0) break;
                        outFs.Write(buf, 0, n);
                        written += n;
                        if (total > 0) progress(Math.Min(1.0, (double)written / total));
                    }
                }
            }
            finally
            {
                Marshal.FreeHGlobal(pRead);
                Marshal.ReleaseComObject(src);
            }
        }

        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        static extern void SHCreateStreamOnFileEx(string pszFile, uint grfMode, uint dwAttributes,
            [MarshalAs(UnmanagedType.Bool)] bool fCreate, IStream pstmTemplate, out IStream ppstm);

        public void Burn(string isoPath, string recorderId, Action<string> log, Action<double> progress, CancellationToken ct)
        {
            if (string.IsNullOrEmpty(recorderId)) throw new Exception("No disc burner selected.");
            dynamic rec = Com("IMAPI2.MsftDiscRecorder2");
            rec.InitializeDiscRecorder(recorderId);
            dynamic fmt = Com("IMAPI2.MsftDiscFormat2Data");
            if (!(bool)fmt.IsRecorderSupported(rec)) throw new Exception("This drive cannot write data discs.");
            if (!(bool)fmt.IsCurrentMediaSupported(rec))
                throw new Exception("Insert a blank recordable disc (DVD±R / BD-R) into the burner and try again.");
            fmt.Recorder = rec;
            fmt.ClientName = "VideoDiscMaker";
            if (!(bool)fmt.MediaHeuristicallyBlank)
                throw new Exception("The disc in the drive is not blank. Insert a blank disc (or erase a rewritable one).");

            long isoSize = new FileInfo(isoPath).Length;
            long free = (long)(int)fmt.FreeSectorsOnMedia * 2048;
            if (free > 0 && isoSize > free)
                throw new Exception($"The image ({isoSize / 1e9:0.00} GB) is larger than the free space on the disc ({free / 1e9:0.00} GB).");

            fmt.ForceMediaToBeClosed = true;
            SHCreateStreamOnFileEx(isoPath, 0x00000020 /* STGM_READ|STGM_SHARE_DENY_WRITE */, 0, false, null, out IStream stream);
            log($"Burning {Path.GetFileName(isoPath)} ({isoSize / 1e9:0.00} GB) - do not remove the disc...");
            progress(-1); // indeterminate
            try { fmt.Write(stream); }
            finally { Marshal.ReleaseComObject(stream); }
            log("Burn complete.");
            try { rec.EjectMedia(); } catch { }
            progress(1);
        }
    }
}
