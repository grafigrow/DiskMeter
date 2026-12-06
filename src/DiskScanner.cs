using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace DiskMeter
{
    public class DriveSummary
    {
        public string Name { get; set; }
        public string VolumeLabel { get; set; }
        public long TotalBytes { get; set; }
        public long FreeBytes { get; set; }
        public long UsedBytes { get { return Math.Max(0L, TotalBytes - FreeBytes); } }
        public double UsedPercent
        {
            get
            {
                if (TotalBytes <= 0) return 0.0;
                return Math.Max(0.0, Math.Min(100.0, (double)UsedBytes * 100.0 / (double)TotalBytes));
            }
        }
        public double FreePercent { get { return Math.Max(0.0, 100.0 - UsedPercent); } }
    }

    public class FolderUsageEntry
    {
        public string Name { get; set; }
        public string FullPath { get; set; }
        public long Bytes { get; set; }
        public int FileCount { get; set; }
        public double SharePercent { get; set; }
    }

    public class FileUsageEntry
    {
        public string Name { get; set; }
        public string DirectoryName { get; set; }
        public string FullPath { get; set; }
        public long Bytes { get; set; }
        public DateTime LastWriteTime { get; set; }
    }

    public class DuplicateGroup
    {
        public long FileSizeBytes { get; set; }
        public string Sha256Hex { get; set; }
        public List<FileUsageEntry> Files { get; set; }

        public DuplicateGroup()
        {
            Files = new List<FileUsageEntry>();
            Sha256Hex = "";
        }

        public long RecoverableBytes
        {
            get
            {
                if (Files == null || Files.Count <= 1) return 0L;
                return FileSizeBytes * (Files.Count - 1L);
            }
        }
    }

    public class DiskScanResult
    {
        public string RootPath { get; set; }
        public DateTime ScannedAt { get; set; }
        public long TotalBytes { get; set; }
        public int TotalFiles { get; set; }
        public int ScannedFolders { get; set; }
        public int SkippedFolders { get; set; }
        public bool WasCancelled { get; set; }
        public List<FolderUsageEntry> TopFolders { get; set; }
        public List<FileUsageEntry> LargestFiles { get; set; }
        public List<DuplicateGroup> DuplicateGroups { get; set; }

        public long TotalRecoverableDuplicateBytes
        {
            get
            {
                long sum = 0L;
                if (DuplicateGroups != null)
                {
                    foreach (DuplicateGroup g in DuplicateGroups)
                    {
                        sum += g.RecoverableBytes;
                    }
                }
                return sum;
            }
        }

        public DiskScanResult()
        {
            RootPath = "";
            ScannedAt = DateTime.Now;
            TopFolders = new List<FolderUsageEntry>();
            LargestFiles = new List<FileUsageEntry>();
            DuplicateGroups = new List<DuplicateGroup>();
        }
    }

    public static class DiskFormatter
    {
        public static string FormatBytes(long bytes)
        {
            if (bytes < 0) bytes = 0;
            if (bytes < 1024L) return bytes + " B";
            if (bytes < 1024L * 1024L) return string.Format("{0:0.0} KB", (double)bytes / 1024.0);
            if (bytes < 1024L * 1024L * 1024L) return string.Format("{0:0.0} MB", (double)bytes / (1024.0 * 1024.0));
            if (bytes < 1024L * 1024L * 1024L * 1024L) return string.Format("{0:0.00} GB", (double)bytes / (1024.0 * 1024.0 * 1024.0));
            return string.Format("{0:0.00} TB", (double)bytes / (1024.0 * 1024.0 * 1024.0 * 1024.0));
        }

        public static string ShortFolderName(string text, int maxChars)
        {
            if (string.IsNullOrEmpty(text)) return "-";
            if (text.Length <= maxChars || maxChars < 4) return text;
            return text.Substring(0, maxChars - 1) + "…";
        }
    }

    public static class DiskScanner
    {
        private const int PartialChunkBytes = 4096;
        private const int MaxLargestFiles = 150;

        public static List<DriveSummary> GetFixedDrives()
        {
            List<DriveSummary> list = new List<DriveSummary>();
            try
            {
                DriveInfo[] drives = DriveInfo.GetDrives();
                foreach (DriveInfo d in drives)
                {
                    try
                    {
                        if (d.DriveType == DriveType.Fixed && d.IsReady)
                        {
                            DriveSummary s = new DriveSummary();
                            s.Name = d.Name.TrimEnd('\\');
                            s.VolumeLabel = string.IsNullOrEmpty(d.VolumeLabel) ? "Local Disk" : d.VolumeLabel;
                            s.TotalBytes = d.TotalSize;
                            s.FreeBytes = d.AvailableFreeSpace;
                            list.Add(s);
                        }
                    }
                    catch { }
                }
            }
            catch { }
            return list;
        }

        public static string GetDefaultScanFolder()
        {
            try
            {
                string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (!string.IsNullOrEmpty(profile))
                {
                    string dl = Path.Combine(profile, "Downloads");
                    if (Directory.Exists(dl)) return dl;
                    if (Directory.Exists(profile)) return profile;
                }
            }
            catch { }
            return Path.GetPathRoot(Environment.SystemDirectory);
        }

        public static DiskScanResult ScanDirectory(string rootPath, Func<bool> shouldCancel, Action<string> onProgress)
        {
            DiskScanResult result = new DiskScanResult();
            if (string.IsNullOrEmpty(rootPath) || !Directory.Exists(rootPath))
            {
                return result;
            }

            string normalizedRoot = Path.GetFullPath(rootPath).TrimEnd('\\');
            if (normalizedRoot.Length == 2 && normalizedRoot[1] == ':')
            {
                normalizedRoot += "\\";
            }
            result.RootPath = normalizedRoot;

            Dictionary<string, FolderUsageEntry> topBuckets = new Dictionary<string, FolderUsageEntry>(StringComparer.OrdinalIgnoreCase);
            List<FileUsageEntry> allFiles = new List<FileUsageEntry>();
            Dictionary<long, List<FileUsageEntry>> bySize = new Dictionary<long, List<FileUsageEntry>>();

            Stack<string> stack = new Stack<string>();
            stack.Push(normalizedRoot);

            int tick = 0;
            while (stack.Count > 0)
            {
                if (shouldCancel != null && shouldCancel())
                {
                    result.WasCancelled = true;
                    break;
                }

                string dir = stack.Pop();
                result.ScannedFolders++;
                tick++;
                if (onProgress != null && (tick % 25 == 1))
                {
                    onProgress("Scanning: " + DiskFormatter.ShortFolderName(dir, 55));
                }

                // Skip NTFS junctions/symlinks so we never double-count or recurse endlessly.
                try
                {
                    FileAttributes attr = File.GetAttributes(dir);
                    if ((attr & FileAttributes.ReparsePoint) == FileAttributes.ReparsePoint &&
                        !string.Equals(dir.TrimEnd('\\'), normalizedRoot.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                }
                catch
                {
                    result.SkippedFolders++;
                    continue;
                }

                string bucketKey = ResolveTopBucket(normalizedRoot, dir);
                FolderUsageEntry bucket;
                if (!topBuckets.TryGetValue(bucketKey, out bucket))
                {
                    bucket = new FolderUsageEntry();
                    bucket.Name = string.Equals(bucketKey, normalizedRoot, StringComparison.OrdinalIgnoreCase)
                        ? "[Root Files]"
                        : Path.GetFileName(bucketKey);
                    if (string.IsNullOrEmpty(bucket.Name)) bucket.Name = bucketKey;
                    bucket.FullPath = bucketKey;
                    topBuckets[bucketKey] = bucket;
                }

                string[] files = null;
                try
                {
                    files = Directory.GetFiles(dir);
                }
                catch
                {
                    result.SkippedFolders++;
                    continue;
                }

                foreach (string filePath in files)
                {
                    try
                    {
                        FileInfo fi = new FileInfo(filePath);
                        if ((fi.Attributes & FileAttributes.ReparsePoint) == FileAttributes.ReparsePoint)
                        {
                            continue;
                        }
                        long len = fi.Length;
                        result.TotalBytes += len;
                        result.TotalFiles++;
                        bucket.Bytes += len;
                        bucket.FileCount++;

                        FileUsageEntry entry = new FileUsageEntry();
                        entry.Name = fi.Name;
                        entry.DirectoryName = fi.DirectoryName ?? dir;
                        entry.FullPath = fi.FullName;
                        entry.Bytes = len;
                        entry.LastWriteTime = fi.LastWriteTime;
                        allFiles.Add(entry);

                        if (len > 0)
                        {
                            List<FileUsageEntry> sizeList;
                            if (!bySize.TryGetValue(len, out sizeList))
                            {
                                sizeList = new List<FileUsageEntry>();
                                bySize[len] = sizeList;
                            }
                            sizeList.Add(entry);
                        }
                    }
                    catch { }
                }

                try
                {
                    string[] subDirs = Directory.GetDirectories(dir);
                    for (int i = subDirs.Length - 1; i >= 0; i--)
                    {
                        stack.Push(subDirs[i]);
                    }
                }
                catch
                {
                    result.SkippedFolders++;
                }
            }

            // Rank top folders
            List<FolderUsageEntry> folderList = new List<FolderUsageEntry>();
            foreach (FolderUsageEntry b in topBuckets.Values)
            {
                if (b.Bytes > 0 || b.FileCount > 0)
                {
                    b.SharePercent = result.TotalBytes > 0 ? ((double)b.Bytes * 100.0 / (double)result.TotalBytes) : 0.0;
                    folderList.Add(b);
                }
            }
            folderList.Sort((a, b) => b.Bytes.CompareTo(a.Bytes));
            result.TopFolders = folderList;

            // Rank top largest files
            allFiles.Sort((a, b) => b.Bytes.CompareTo(a.Bytes));
            int limit = Math.Min(MaxLargestFiles, allFiles.Count);
            for (int i = 0; i < limit; i++)
            {
                result.LargestFiles.Add(allFiles[i]);
            }

            // 2-Stage SHA-256 Duplicate Detection
            if (!result.WasCancelled)
            {
                if (onProgress != null) onProgress("Comparing potential duplicate files...");
                result.DuplicateGroups = FindDuplicates(bySize, shouldCancel, onProgress);
            }

            result.ScannedAt = DateTime.Now;
            return result;
        }

        private static string ResolveTopBucket(string normalizedRoot, string dir)
        {
            string r = normalizedRoot.TrimEnd('\\');
            string d = dir.TrimEnd('\\');
            if (string.Equals(r, d, StringComparison.OrdinalIgnoreCase))
            {
                return normalizedRoot;
            }

            string prefix = r + "\\";
            if (d.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                string rel = d.Substring(prefix.Length);
                int idx = rel.IndexOf('\\');
                string topChild = idx >= 0 ? rel.Substring(0, idx) : rel;
                return Path.Combine(normalizedRoot, topChild);
            }
            return dir;
        }

        private static List<DuplicateGroup> FindDuplicates(
            Dictionary<long, List<FileUsageEntry>> bySize,
            Func<bool> shouldCancel,
            Action<string> onProgress)
        {
            List<DuplicateGroup> duplicates = new List<DuplicateGroup>();

            List<long> candidateSizes = new List<long>();
            foreach (KeyValuePair<long, List<FileUsageEntry>> kv in bySize)
            {
                if (kv.Value.Count >= 2)
                {
                    candidateSizes.Add(kv.Key);
                }
            }
            candidateSizes.Sort((a, b) => b.CompareTo(a));

            int processed = 0;
            foreach (long size in candidateSizes)
            {
                if (shouldCancel != null && shouldCancel()) break;
                processed++;
                if (onProgress != null && (processed % 20 == 1))
                {
                    onProgress(string.Format("Hashing duplicate candidates ({0}/{1})...", processed, candidateSizes.Count));
                }

                List<FileUsageEntry> candidates = bySize[size];
                Dictionary<string, List<FileUsageEntry>> byPartial = new Dictionary<string, List<FileUsageEntry>>(StringComparer.Ordinal);
                foreach (FileUsageEntry f in candidates)
                {
                    if (shouldCancel != null && shouldCancel()) break;
                    string pHash = ComputePartialSha256(f.FullPath, size);
                    if (string.IsNullOrEmpty(pHash)) continue;
                    List<FileUsageEntry> pList;
                    if (!byPartial.TryGetValue(pHash, out pList))
                    {
                        pList = new List<FileUsageEntry>();
                        byPartial[pHash] = pList;
                    }
                    pList.Add(f);
                }

                foreach (List<FileUsageEntry> pGroup in byPartial.Values)
                {
                    if (pGroup.Count < 2) continue;

                    Dictionary<string, List<FileUsageEntry>> byFull = new Dictionary<string, List<FileUsageEntry>>(StringComparer.Ordinal);
                    foreach (FileUsageEntry f in pGroup)
                    {
                        if (shouldCancel != null && shouldCancel()) break;
                        string fullHash = ComputeFullSha256(f.FullPath);
                        if (string.IsNullOrEmpty(fullHash)) continue;
                        List<FileUsageEntry> fList;
                        if (!byFull.TryGetValue(fullHash, out fList))
                        {
                            fList = new List<FileUsageEntry>();
                            byFull[fullHash] = fList;
                        }
                        fList.Add(f);
                    }

                    foreach (KeyValuePair<string, List<FileUsageEntry>> fg in byFull)
                    {
                        if (fg.Value.Count < 2) continue;
                        // Keep oldest / shortest path first as original
                        fg.Value.Sort((a, b) =>
                        {
                            int cmp = a.LastWriteTime.CompareTo(b.LastWriteTime);
                            if (cmp != 0) return cmp;
                            int lcmp = a.FullPath.Length.CompareTo(b.FullPath.Length);
                            if (lcmp != 0) return lcmp;
                            return string.Compare(a.FullPath, b.FullPath, StringComparison.OrdinalIgnoreCase);
                        });

                        DuplicateGroup grp = new DuplicateGroup();
                        grp.FileSizeBytes = size;
                        grp.Sha256Hex = fg.Key;
                        grp.Files = fg.Value;
                        duplicates.Add(grp);
                    }
                }
            }

            duplicates.Sort((a, b) => b.RecoverableBytes.CompareTo(a.RecoverableBytes));
            return duplicates;
        }

        public static string ComputePartialSha256(string filePath, long knownSize)
        {
            try
            {
                using (FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (SHA256 sha = SHA256.Create())
                {
                    byte[] lenBytes = BitConverter.GetBytes(knownSize);
                    sha.TransformBlock(lenBytes, 0, lenBytes.Length, null, 0);

                    byte[] head = new byte[(int)Math.Min(PartialChunkBytes, knownSize)];
                    int rHead = fs.Read(head, 0, head.Length);
                    if (rHead > 0) sha.TransformBlock(head, 0, rHead, null, 0);

                    if (knownSize > PartialChunkBytes * 2)
                    {
                        fs.Seek(-PartialChunkBytes, SeekOrigin.End);
                        byte[] tail = new byte[PartialChunkBytes];
                        int rTail = fs.Read(tail, 0, tail.Length);
                        if (rTail > 0) sha.TransformBlock(tail, 0, rTail, null, 0);
                    }

                    sha.TransformFinalBlock(new byte[0], 0, 0);
                    return BytesToHex(sha.Hash);
                }
            }
            catch
            {
                return "";
            }
        }

        public static string ComputeFullSha256(string filePath)
        {
            try
            {
                using (FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 65536))
                using (SHA256 sha = SHA256.Create())
                {
                    byte[] hash = sha.ComputeHash(fs);
                    return BytesToHex(hash);
                }
            }
            catch
            {
                return "";
            }
        }

        private static string BytesToHex(byte[] bytes)
        {
            StringBuilder sb = new StringBuilder(bytes.Length * 2);
            for (int i = 0; i < bytes.Length; i++)
            {
                sb.Append(bytes[i].ToString("x2"));
            }
            return sb.ToString();
        }
    }
}
