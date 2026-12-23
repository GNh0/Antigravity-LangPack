using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace LanguagePackSetup.Services
{
    internal static class HookMarkers
    {
        public const string MainStart = "/* === AGY_LANGPACK_MAIN_START === */";
        public const string MainEnd = "/* === AGY_LANGPACK_MAIN_END === */";
        public const string PreloadStart = "/* === AGY_LANGPACK_PRELOAD_START === */";
        public const string PreloadEnd = "/* === AGY_LANGPACK_PRELOAD_END === */";

        public static bool HasMainHook(string src)
        {
            return src != null && src.Contains(MainStart) && src.Contains(MainEnd);
        }

        public static bool HasPreloadHook(string src)
        {
            return src != null && src.Contains(PreloadStart) && src.Contains(PreloadEnd);
        }

        public static string StripBlock(string src, string startMarker, string endMarker)
        {
            if (string.IsNullOrEmpty(src)) return src ?? string.Empty;
            int startIdx = src.IndexOf(startMarker, StringComparison.Ordinal);
            if (startIdx < 0) return src;
            int endIdx = src.IndexOf(endMarker, startIdx, StringComparison.Ordinal);
            if (endIdx < 0) return src;

            string before = src.Substring(0, startIdx);
            if (before.EndsWith("\r\n")) before = before.Substring(0, before.Length - 2);
            else if (before.EndsWith("\n")) before = before.Substring(0, before.Length - 1);

            string after = src.Substring(endIdx + endMarker.Length);
            if (after.StartsWith("\r\n")) after = after.Substring(2);
            else if (after.StartsWith("\n")) after = after.Substring(1);

            return string.IsNullOrEmpty(after) ? before : before + "\n" + after;
        }

        private static string Wrap(string start, string body, string end)
        {
            return "\n" + start + "\n;" + body.Trim() + "\n" + end + "\n";
        }

        public static string ApplyMainHook(string src, string hook)
        {
            return StripBlock(src, MainStart, MainEnd) + Wrap(MainStart, hook, MainEnd);
        }

        public static string RemoveMainHook(string src)
        {
            return StripBlock(src, MainStart, MainEnd);
        }

        public static string ApplyPreloadHook(string src, string hook)
        {
            return StripBlock(src, PreloadStart, PreloadEnd) + Wrap(PreloadStart, hook, PreloadEnd);
        }

        public static string RemovePreloadHook(string src)
        {
            return StripBlock(src, PreloadStart, PreloadEnd);
        }
    }

    internal static class AsarPatcher
    {
        private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);
        private const int StreamBufferSize = 65536;

        private sealed class EntryCopyPlan
        {
            public byte[] ReplacementBytes;
            public long SourceOffset;
            public long Size;
        }

        private static JavaScriptSerializer CreateSerializer()
        {
            var js = new JavaScriptSerializer();
            js.MaxJsonLength = int.MaxValue;
            js.RecursionLimit = 256;
            return js;
        }

        private static void ReadHeader(FileStream fs, out Dictionary<string, object> tree, out long dataOffset)
        {
            if (fs.Length < 16)
            {
                throw new InvalidDataException("ASAR 파일 크기가 너무 작습니다.");
            }
            fs.Position = 0;
            byte[] prefix = new byte[16];
            ReadExact(fs, prefix, 0, 16);

            uint sizePickle = BitConverter.ToUInt32(prefix, 0);
            uint headerPickleSize = BitConverter.ToUInt32(prefix, 4);
            uint jsonByteLen = BitConverter.ToUInt32(prefix, 12);

            if (sizePickle != 4)
            {
                throw new InvalidDataException("유효한 ASAR 헤더 형식이 아닙니다.");
            }
            if (jsonByteLen == 0 || jsonByteLen > int.MaxValue || (long)jsonByteLen > fs.Length - 16)
            {
                throw new InvalidDataException("ASAR 헤더 길이가 손상되었습니다.");
            }

            byte[] jsonBuf = new byte[(int)jsonByteLen];
            ReadExact(fs, jsonBuf, 0, (int)jsonByteLen);
            string json = Utf8NoBom.GetString(jsonBuf);

            var ser = CreateSerializer();
            tree = ser.Deserialize<Dictionary<string, object>>(json);
            if (tree == null || !tree.ContainsKey("files"))
            {
                throw new InvalidDataException("ASAR 파일 트리 JSON을 파싱하지 못했습니다.");
            }

            dataOffset = 8L + headerPickleSize;
            if (dataOffset > fs.Length)
            {
                throw new InvalidDataException("ASAR 데이터 오프셋이 파일 크기를 초과합니다.");
            }
        }

        private static void ReadExact(Stream s, byte[] buffer, int offset, int count)
        {
            int total = 0;
            while (total < count)
            {
                int read = s.Read(buffer, offset + total, count - total);
                if (read <= 0) throw new EndOfStreamException("ASAR 읽기 중 예기치 않은 EOF가 발생했습니다.");
                total += read;
            }
        }

        private static Dictionary<string, object> FindNode(Dictionary<string, object> tree, string relPath)
        {
            string[] parts = relPath.Replace('\\', '/').Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            Dictionary<string, object> cur = tree;
            foreach (string part in parts)
            {
                object filesObj;
                if (cur == null || !cur.TryGetValue("files", out filesObj)) return null;
                var files = filesObj as Dictionary<string, object>;
                if (files == null) return null;
                object nextObj;
                if (!files.TryGetValue(part, out nextObj)) return null;
                cur = nextObj as Dictionary<string, object>;
            }
            return cur;
        }

        /// <summary>False when an entry is cut off or no longer matches its checksum.</summary>
        public static bool IsIntact(string asarPath)
        {
            using (var fs = new FileStream(asarPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                Dictionary<string, object> tree;
                long dataOffset;
                ReadHeader(fs, out tree, out dataOffset);
                return IsIntact(fs, tree, dataOffset);
            }
        }

        private static bool IsIntact(FileStream fs, Dictionary<string, object> node, long dataOffset)
        {
            object files;
            if (node.TryGetValue("files", out files))
            {
                foreach (object child in ((Dictionary<string, object>)files).Values)
                {
                    if (!IsIntact(fs, (Dictionary<string, object>)child, dataOffset)) return false;
                }
                return true;
            }
            if (node.ContainsKey("link") || IsTruthy(node, "unpacked")) return true;

            int size = Convert.ToInt32(node["size"], CultureInfo.InvariantCulture);
            long start = dataOffset + long.Parse(Convert.ToString(node["offset"], CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
            if (size < 0 || start < dataOffset || start + size > fs.Length) return false;

            object value;
            var integrity = node.TryGetValue("integrity", out value) ? value as Dictionary<string, object> : null;
            if (integrity == null || Convert.ToString(integrity["algorithm"]) != "SHA256") return true;
            var bytes = new byte[size];
            fs.Position = start;
            ReadExact(fs, bytes, 0, size);
            using (var sha = SHA256.Create())
            {
                return ToHex(sha.ComputeHash(bytes)) == Convert.ToString(integrity["hash"]);
            }
        }

        public static string ReadFileText(string asarPath, string relPath)
        {
            using (var fs = new FileStream(asarPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                Dictionary<string, object> tree;
                long dataOffset;
                ReadHeader(fs, out tree, out dataOffset);
                var node = FindNode(tree, relPath);
                if (node == null || node.ContainsKey("files") || node.ContainsKey("link")) return null;
                if (IsTruthy(node, "unpacked")) return null;
                if (!node.ContainsKey("size") || !node.ContainsKey("offset")) return null;

                int size = Convert.ToInt32(node["size"], CultureInfo.InvariantCulture);
                long offset = long.Parse(Convert.ToString(node["offset"], CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
                if (size < 0 || offset < 0 || dataOffset + offset + size > fs.Length)
                {
                    throw new InvalidDataException("ASAR 엔트리 범위가 손상되었습니다: " + relPath);
                }

                byte[] buf = new byte[size];
                fs.Position = dataOffset + offset;
                if (size > 0) ReadExact(fs, buf, 0, size);
                return Utf8NoBom.GetString(buf);
            }
        }

        public static void RewriteAsar(string srcAsarPath, string dstAsarPath, Dictionary<string, string> textReplacements)
        {
            var byteMap = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            foreach (var kv in textReplacements)
            {
                string key = kv.Key.Replace('\\', '/').TrimStart('/');
                byteMap[key] = Utf8NoBom.GetBytes(kv.Value);
            }

            var matchedKeys = new HashSet<string>(StringComparer.Ordinal);

            using (var src = new FileStream(srcAsarPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                Dictionary<string, object> tree;
                long dataOffset;
                ReadHeader(src, out tree, out dataOffset);

                var plan = new List<EntryCopyPlan>();
                long nextOffset = 0;

                BuildCopyPlan(src.Length, dataOffset, tree, "", byteMap, matchedKeys, plan, ref nextOffset);

                // 요청된 치환 대상이 실제로 모두 반영되었는지 검증
                foreach (string key in byteMap.Keys)
                {
                    if (!matchedKeys.Contains(key))
                    {
                        throw new InvalidOperationException("ASAR 내부에서 치환 대상 파일을 찾지 못했습니다: " + key);
                    }
                }

                var ser = CreateSerializer();
                string json = ser.Serialize(tree);
                byte[] jsonBuf = Utf8NoBom.GetBytes(json);
                int padLen = (4 - (jsonBuf.Length % 4)) % 4;
                uint headerJsonPickleSize = (uint)(4 + jsonBuf.Length + padLen);
                uint headerPickleSize = 4 + headerJsonPickleSize;

                byte[] copyBuf = new byte[StreamBufferSize];

                using (var dst = new FileStream(dstAsarPath, FileMode.Create, FileAccess.Write, FileShare.None))
                using (var bw = new BinaryWriter(dst))
                {
                    bw.Write((uint)4);
                    bw.Write(headerPickleSize);
                    bw.Write(headerJsonPickleSize);
                    bw.Write((uint)jsonBuf.Length);
                    bw.Write(jsonBuf);
                    if (padLen > 0) bw.Write(new byte[padLen]);
                    bw.Flush();

                    // 미변경 대용량 파일은 메모리에 쌓지 않고 스트리밍 복사
                    foreach (var entry in plan)
                    {
                        if (entry.ReplacementBytes != null)
                        {
                            if (entry.ReplacementBytes.Length > 0)
                            {
                                dst.Write(entry.ReplacementBytes, 0, entry.ReplacementBytes.Length);
                            }
                        }
                        else if (entry.Size > 0)
                        {
                            src.Position = entry.SourceOffset;
                            long remaining = entry.Size;
                            while (remaining > 0)
                            {
                                int toRead = (int)Math.Min(copyBuf.Length, remaining);
                                int read = src.Read(copyBuf, 0, toRead);
                                if (read <= 0) throw new EndOfStreamException("ASAR 스트리밍 복사 중 EOF가 발생했습니다.");
                                dst.Write(copyBuf, 0, read);
                                remaining -= read;
                            }
                        }
                    }
                    dst.Flush(true);
                }
            }
        }

        private static void BuildCopyPlan(
            long srcLength,
            long dataOffset,
            Dictionary<string, object> node,
            string prefix,
            Dictionary<string, byte[]> replacements,
            HashSet<string> matchedKeys,
            List<EntryCopyPlan> plan,
            ref long nextOffset)
        {
            object filesObj;
            if (node.TryGetValue("files", out filesObj))
            {
                var files = filesObj as Dictionary<string, object>;
                if (files != null)
                {
                    foreach (var kv in files)
                    {
                        var child = kv.Value as Dictionary<string, object>;
                        if (child == null) continue;
                        string childPath = string.IsNullOrEmpty(prefix) ? kv.Key : prefix + "/" + kv.Key;
                        BuildCopyPlan(srcLength, dataOffset, child, childPath, replacements, matchedKeys, plan, ref nextOffset);
                    }
                }
                return;
            }

            if (IsTruthy(node, "unpacked") || node.ContainsKey("link"))
            {
                return;
            }

            byte[] repBytes;
            if (replacements.TryGetValue(prefix, out repBytes))
            {
                matchedKeys.Add(prefix);
                node["size"] = repBytes.Length;
                UpdateIntegrityIfPresent(node, repBytes);
                node["offset"] = nextOffset.ToString(CultureInfo.InvariantCulture);
                plan.Add(new EntryCopyPlan
                {
                    ReplacementBytes = repBytes,
                    Size = repBytes.Length
                });
                nextOffset += repBytes.Length;
            }
            else
            {
                long size = Convert.ToInt64(node["size"], CultureInfo.InvariantCulture);
                long origOffset = long.Parse(Convert.ToString(node["offset"], CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
                if (size < 0 || origOffset < 0 || dataOffset + origOffset + size > srcLength)
                {
                    throw new InvalidDataException("ASAR 원본 엔트리 범위가 손상되었습니다: " + prefix);
                }
                node["offset"] = nextOffset.ToString(CultureInfo.InvariantCulture);
                plan.Add(new EntryCopyPlan
                {
                    SourceOffset = dataOffset + origOffset,
                    Size = size
                });
                nextOffset += size;
            }
        }

        private static void UpdateIntegrityIfPresent(Dictionary<string, object> node, byte[] payload)
        {
            object integrityObj;
            if (!node.TryGetValue("integrity", out integrityObj)) return;
            var integ = integrityObj as Dictionary<string, object>;
            if (integ == null) return;

            object algObj;
            if (!integ.TryGetValue("algorithm", out algObj)) return;
            if (!string.Equals(Convert.ToString(algObj, CultureInfo.InvariantCulture), "SHA256", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            int blockSize = 4 * 1024 * 1024;
            object bsObj;
            if (integ.TryGetValue("blockSize", out bsObj) && bsObj != null)
            {
                int parsedBs = Convert.ToInt32(bsObj, CultureInfo.InvariantCulture);
                if (parsedBs > 0) blockSize = parsedBs;
            }

            var blocks = new List<string>();
            using (var sha = SHA256.Create())
            {
                if (payload.Length == 0)
                {
                    blocks.Add(ToHex(sha.ComputeHash(new byte[0])));
                }
                else
                {
                    for (int off = 0; off < payload.Length; off += blockSize)
                    {
                        int len = Math.Min(blockSize, payload.Length - off);
                        blocks.Add(ToHex(sha.ComputeHash(payload, off, len)));
                    }
                }
                integ["hash"] = ToHex(sha.ComputeHash(payload));
                integ["blockSize"] = blockSize;
                integ["blocks"] = blocks.ToArray();
            }
        }

        private static bool IsTruthy(Dictionary<string, object> dict, string key)
        {
            object val;
            if (!dict.TryGetValue(key, out val) || val == null) return false;
            if (val is bool) return (bool)val;
            bool parsed;
            if (!bool.TryParse(Convert.ToString(val, CultureInfo.InvariantCulture), out parsed))
            {
                return false;
            }
            if (parsed)
            {
                return true;
            }
            return false;
        }

        private static string ToHex(byte[] bytes)
        {
            var sb = new StringBuilder(bytes.Length * 2);
            foreach (byte b in bytes) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
            return sb.ToString();
        }
    }
}
