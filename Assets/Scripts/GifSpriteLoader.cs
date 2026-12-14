using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// 从 GIF 字节或 Sprite 解码动画帧（Unity 默认不会播放 GIF）。
/// 编辑器下会把 GIF 原始字节嵌入资源，构建后靠嵌入字节解码，不再依赖 AssetDatabase。
/// </summary>
public static class GifSpriteLoader
{
    public static Sprite[] LoadFramesFromSprite(
        Sprite source,
        byte[] embeddedGifBytes = null,
        Sprite[] embeddedSpriteSheetFrames = null)
    {
        float ppu = source != null ? source.pixelsPerUnit : 100f;

        if (embeddedGifBytes != null && embeddedGifBytes.Length >= 14)
        {
            Sprite[] fromEmbed = DecodeGif(embeddedGifBytes, ppu);
            if (fromEmbed != null && fromEmbed.Length > 0)
                return fromEmbed;
        }

        if (embeddedSpriteSheetFrames != null && embeddedSpriteSheetFrames.Length > 1)
        {
            var valid = new List<Sprite>(embeddedSpriteSheetFrames.Length);
            for (int i = 0; i < embeddedSpriteSheetFrames.Length; i++)
            {
                if (embeddedSpriteSheetFrames[i] != null)
                    valid.Add(embeddedSpriteSheetFrames[i]);
            }

            if (valid.Count > 1)
                return valid.ToArray();
        }

#if UNITY_EDITOR
        if (source != null)
        {
            string path = AssetDatabase.GetAssetPath(source);
            if (!string.IsNullOrEmpty(path))
            {
                var multi = LoadAllSpritesAtPath(path);
                if (multi.Length > 1)
                    return multi;

                if (path.EndsWith(".gif", StringComparison.OrdinalIgnoreCase) &&
                    File.Exists(path))
                {
                    byte[] bytes = File.ReadAllBytes(path);
                    Sprite[] decoded = DecodeGif(bytes, ppu);
                    if (decoded.Length > 0)
                        return decoded;
                }
            }
        }
#endif

        if (source == null)
            return Array.Empty<Sprite>();
        return new[] { source };
    }

    public static Sprite[] LoadFramesFromBytes(byte[] gifBytes, float pixelsPerUnit = 100f)
    {
        if (gifBytes == null || gifBytes.Length < 14)
            return Array.Empty<Sprite>();
        return DecodeGif(gifBytes, pixelsPerUnit);
    }

    /// <summary>
    /// 编辑器：若 Sprite 来自 .gif，读入原始字节供构建使用；否则清空。
    /// </summary>
    public static bool TryRefreshEmbeddedGifBytes(Sprite source, ref byte[] embeddedGifBytes)
    {
#if UNITY_EDITOR
        if (source == null)
        {
            if (embeddedGifBytes != null && embeddedGifBytes.Length > 0)
            {
                embeddedGifBytes = null;
                return true;
            }

            return false;
        }

        string path = AssetDatabase.GetAssetPath(source);
        if (string.IsNullOrEmpty(path) ||
            !path.EndsWith(".gif", StringComparison.OrdinalIgnoreCase) ||
            !File.Exists(path))
        {
            if (embeddedGifBytes != null && embeddedGifBytes.Length > 0)
            {
                embeddedGifBytes = null;
                return true;
            }

            return false;
        }

        byte[] bytes = File.ReadAllBytes(path);
        if (embeddedGifBytes != null &&
            embeddedGifBytes.Length == bytes.Length &&
            BytesEqual(embeddedGifBytes, bytes))
            return false;

        embeddedGifBytes = bytes;
        return true;
#else
        return false;
#endif
    }

    /// <summary>
    /// 编辑器：若 Sprite 来自多切片图集，收集全部切片供运行时播放；否则清空。
    /// </summary>
    public static bool TryRefreshEmbeddedSpriteSheetFrames(
        Sprite source,
        ref Sprite[] embeddedSpriteSheetFrames)
    {
#if UNITY_EDITOR
        if (source == null)
        {
            if (embeddedSpriteSheetFrames != null && embeddedSpriteSheetFrames.Length > 0)
            {
                embeddedSpriteSheetFrames = null;
                return true;
            }

            return false;
        }

        string path = AssetDatabase.GetAssetPath(source);
        if (string.IsNullOrEmpty(path))
        {
            if (embeddedSpriteSheetFrames != null && embeddedSpriteSheetFrames.Length > 0)
            {
                embeddedSpriteSheetFrames = null;
                return true;
            }

            return false;
        }

        Sprite[] multi = LoadAllSpritesAtPath(path);
        if (multi.Length <= 1)
        {
            if (embeddedSpriteSheetFrames != null && embeddedSpriteSheetFrames.Length > 0)
            {
                embeddedSpriteSheetFrames = null;
                return true;
            }

            return false;
        }

        if (SpriteArraysEqual(embeddedSpriteSheetFrames, multi))
            return false;

        embeddedSpriteSheetFrames = multi;
        return true;
#else
        return false;
#endif
    }

#if UNITY_EDITOR
    private static bool SpriteArraysEqual(Sprite[] a, Sprite[] b)
    {
        if (a == null && b == null)
            return true;
        if (a == null || b == null || a.Length != b.Length)
            return false;
        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] != b[i])
                return false;
        }

        return true;
    }

    private static bool BytesEqual(byte[] a, byte[] b)
    {
        if (a == null || b == null || a.Length != b.Length)
            return false;
        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] != b[i])
                return false;
        }

        return true;
    }

    private static Sprite[] LoadAllSpritesAtPath(string path)
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
        if (assets == null || assets.Length == 0)
            return Array.Empty<Sprite>();

        var list = new List<Sprite>();
        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is Sprite sp)
                list.Add(sp);
        }

        list.Sort(CompareSpriteFrameOrder);
        return list.ToArray();
    }
#endif

    /// <summary>序列帧排序：同图集按纹理 Y 从上到下，否则按名称末尾数字。</summary>
    public static int CompareSpriteFrameOrder(Sprite a, Sprite b)
    {
        if (a == null && b == null)
            return 0;
        if (a == null)
            return 1;
        if (b == null)
            return -1;

        if (a.texture != null && a.texture == b.texture)
        {
            int yCmp = b.rect.y.CompareTo(a.rect.y);
            if (yCmp != 0)
                return yCmp;

            int xCmp = a.rect.x.CompareTo(b.rect.x);
            if (xCmp != 0)
                return xCmp;
        }

        string nameA = a.name ?? string.Empty;
        string nameB = b.name ?? string.Empty;
        if (TryParseTrailingFrameIndex(nameA, out int indexA) &&
            TryParseTrailingFrameIndex(nameB, out int indexB) &&
            indexA != indexB)
            return indexA.CompareTo(indexB);

        return string.CompareOrdinal(nameA, nameB);
    }

    private static bool TryParseTrailingFrameIndex(string spriteName, out int index)
    {
        index = 0;
        if (string.IsNullOrEmpty(spriteName))
            return false;

        int end = spriteName.Length - 1;
        if (end < 0 || !char.IsDigit(spriteName[end]))
            return false;

        int start = end;
        while (start >= 0 && char.IsDigit(spriteName[start]))
            start--;

        string digits = spriteName.Substring(start + 1, end - start);
        return int.TryParse(digits, out index);
    }

    /// <summary>对已排序的帧数组做稳定排序。</summary>
    public static void SortSpriteFrames(Sprite[] frames)
    {
        if (frames == null || frames.Length < 2)
            return;

        Array.Sort(frames, CompareSpriteFrameOrder);
    }

    private static Sprite[] DecodeGif(byte[] data, float pixelsPerUnit)
    {
        try
        {
            using (var stream = new MemoryStream(data))
            using (var br = new BinaryReader(stream))
            {
                string header = new string(br.ReadChars(6));
                if (header != "GIF87a" && header != "GIF89a")
                    return Array.Empty<Sprite>();

                int width = br.ReadUInt16();
                int height = br.ReadUInt16();
                byte packed = br.ReadByte();
                br.ReadByte(); // bg color
                br.ReadByte(); // aspect

                bool hasGct = (packed & 0x80) != 0;
                int gctSize = 2 << (packed & 0x07);
                Color32[] gct = hasGct ? ReadColorTable(br, gctSize) : null;

                var canvas = new Color32[width * height];
                var previous = new Color32[width * height];
                for (int i = 0; i < canvas.Length; i++)
                    canvas[i] = new Color32(0, 0, 0, 0);

                var frames = new List<Sprite>();
                int transparentIndex = -1;
                int disposal = 0;

                while (stream.Position < stream.Length)
                {
                    byte block = br.ReadByte();
                    if (block == 0x3B)
                        break;

                    if (block == 0x21)
                    {
                        byte label = br.ReadByte();
                        if (label == 0xF9)
                        {
                            br.ReadByte(); // block size
                            byte flags = br.ReadByte();
                            br.ReadUInt16(); // delay (1/100s) — fps 由效果资源配置
                            byte trans = br.ReadByte();
                            transparentIndex = (flags & 0x01) != 0 ? trans : -1;
                            disposal = (flags >> 2) & 0x07;
                            br.ReadByte(); // terminator
                        }
                        else
                        {
                            SkipSubBlocks(br);
                        }

                        continue;
                    }

                    if (block != 0x2C)
                    {
                        SkipSubBlocks(br);
                        continue;
                    }

                    int left = br.ReadUInt16();
                    int top = br.ReadUInt16();
                    int iw = br.ReadUInt16();
                    int ih = br.ReadUInt16();
                    byte ipacked = br.ReadByte();
                    bool hasLct = (ipacked & 0x80) != 0;
                    bool interlace = (ipacked & 0x40) != 0;
                    int lctSize = 2 << (ipacked & 0x07);
                    Color32[] lct = hasLct ? ReadColorTable(br, lctSize) : null;
                    Color32[] table = lct ?? gct;
                    if (table == null)
                        return Array.Empty<Sprite>();

                    if (disposal == 3)
                        Array.Copy(canvas, previous, canvas.Length);
                    else if (disposal == 2)
                    {
                        // clear to transparent — approximate full clear of draw rect later
                    }
                    else
                        Array.Copy(canvas, previous, canvas.Length);

                    int lzwMin = br.ReadByte();
                    byte[] indices = DecodeLzw(br, lzwMin, iw * ih);
                    DrawFrame(canvas, indices, table, left, top, iw, ih, width, height,
                        transparentIndex, interlace);

                    var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
                    {
                        filterMode = FilterMode.Point,
                        wrapMode = TextureWrapMode.Clamp,
                        name = $"GifFrame_{frames.Count}"
                    };
                    // Unity textures are bottom-up; flip Y
                    var flipped = new Color32[width * height];
                    for (int y = 0; y < height; y++)
                    {
                        int src = y * width;
                        int dst = (height - 1 - y) * width;
                        Array.Copy(canvas, src, flipped, dst, width);
                    }

                    tex.SetPixels32(flipped);
                    tex.Apply(false, true);
                    frames.Add(Sprite.Create(
                        tex,
                        new Rect(0, 0, width, height),
                        new Vector2(0.5f, 0.5f),
                        pixelsPerUnit));

                    if (disposal == 2)
                    {
                        for (int y = 0; y < ih; y++)
                        {
                            int py = top + y;
                            if (py < 0 || py >= height)
                                continue;
                            for (int x = 0; x < iw; x++)
                            {
                                int px = left + x;
                                if (px < 0 || px >= width)
                                    continue;
                                canvas[py * width + px] = new Color32(0, 0, 0, 0);
                            }
                        }
                    }
                    else if (disposal == 3)
                        Array.Copy(previous, canvas, canvas.Length);
                }

                return frames.ToArray();
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[GifSpriteLoader] Decode failed: {e.Message}");
            return Array.Empty<Sprite>();
        }
    }

    private static Color32[] ReadColorTable(BinaryReader br, int count)
    {
        var table = new Color32[count];
        for (int i = 0; i < count; i++)
        {
            byte r = br.ReadByte();
            byte g = br.ReadByte();
            byte b = br.ReadByte();
            table[i] = new Color32(r, g, b, 255);
        }

        return table;
    }

    private static void SkipSubBlocks(BinaryReader br)
    {
        while (true)
        {
            byte size = br.ReadByte();
            if (size == 0)
                return;
            br.BaseStream.Position += size;
        }
    }

    private static void DrawFrame(
        Color32[] canvas,
        byte[] indices,
        Color32[] table,
        int left,
        int top,
        int iw,
        int ih,
        int width,
        int height,
        int transparentIndex,
        bool interlace)
    {
        if (indices == null || indices.Length == 0)
            return;

        int[] rowOrder = interlace
            ? BuildInterlaceRows(ih)
            : null;

        for (int i = 0; i < iw * ih && i < indices.Length; i++)
        {
            int ix = i % iw;
            int iy = i / iw;
            if (rowOrder != null)
                iy = rowOrder[iy];

            int px = left + ix;
            int py = top + iy;
            if (px < 0 || px >= width || py < 0 || py >= height)
                continue;

            int colorIndex = indices[i];
            if (colorIndex == transparentIndex)
                continue;

            if (colorIndex < 0 || colorIndex >= table.Length)
                continue;

            canvas[py * width + px] = table[colorIndex];
        }
    }

    private static int[] BuildInterlaceRows(int height)
    {
        var rows = new int[height];
        int idx = 0;
        for (int y = 0; y < height; y += 8)
            rows[idx++] = y;
        for (int y = 4; y < height; y += 8)
            rows[idx++] = y;
        for (int y = 2; y < height; y += 4)
            rows[idx++] = y;
        for (int y = 1; y < height; y += 2)
            rows[idx++] = y;
        return rows;
    }

    private static byte[] DecodeLzw(BinaryReader br, int minCodeSize, int expected)
    {
        var data = new List<byte>(Math.Max(64, expected));
        while (true)
        {
            byte size = br.ReadByte();
            if (size == 0)
                break;
            for (int i = 0; i < size; i++)
                data.Add(br.ReadByte());
        }

        return LzwDecode(data.ToArray(), minCodeSize, expected);
    }

    private static byte[] LzwDecode(byte[] data, int minCodeSize, int expected)
    {
        int clear = 1 << minCodeSize;
        int end = clear + 1;
        int codeSize = minCodeSize + 1;
        int nextCode = end + 1;

        var dict = new List<byte[]>(4096);
        void ResetDict()
        {
            dict.Clear();
            for (int i = 0; i < clear; i++)
                dict.Add(new[] { (byte)i });
            dict.Add(null); // clear
            dict.Add(null); // end
            codeSize = minCodeSize + 1;
            nextCode = end + 1;
        }

        ResetDict();

        var output = new List<byte>(expected > 0 ? expected : 256);
        int bitPos = 0;
        int bitLen = data.Length * 8;

        int ReadCode()
        {
            if (bitPos + codeSize > bitLen)
                return -1;
            int code = 0;
            for (int i = 0; i < codeSize; i++)
            {
                int byteIndex = bitPos >> 3;
                int bitIndex = bitPos & 7;
                if ((data[byteIndex] & (1 << bitIndex)) != 0)
                    code |= 1 << i;
                bitPos++;
            }

            return code;
        }

        int code = ReadCode();
        if (code == clear)
            code = ReadCode();
        if (code < 0 || code >= dict.Count || dict[code] == null)
            return output.ToArray();

        byte[] prev = dict[code];
        output.AddRange(prev);

        while (true)
        {
            code = ReadCode();
            if (code < 0 || code == end)
                break;
            if (code == clear)
            {
                ResetDict();
                code = ReadCode();
                if (code < 0 || code == end)
                    break;
                if (code >= dict.Count || dict[code] == null)
                    break;
                prev = dict[code];
                output.AddRange(prev);
                continue;
            }

            byte[] entry;
            if (code < dict.Count && dict[code] != null)
                entry = dict[code];
            else if (code == nextCode)
            {
                entry = new byte[prev.Length + 1];
                Array.Copy(prev, entry, prev.Length);
                entry[prev.Length] = prev[0];
            }
            else
                break;

            output.AddRange(entry);

            if (nextCode < 4096)
            {
                var neu = new byte[prev.Length + 1];
                Array.Copy(prev, neu, prev.Length);
                neu[prev.Length] = entry[0];
                dict.Add(neu);
                nextCode++;
                if (nextCode == (1 << codeSize) && codeSize < 12)
                    codeSize++;
            }

            prev = entry;
        }

        return output.ToArray();
    }
}
