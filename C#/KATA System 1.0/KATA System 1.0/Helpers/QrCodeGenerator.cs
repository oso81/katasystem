using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace KATASystem_1_0.Helpers
{
    /// <summary>
    /// مولّد رمز استجابة سريعة (QR Code — ISO/IEC 18004، وضع Byte، تصحيح أخطاء L، الإصدارات 1–10)
    /// مع ترميز ZATCA TLV Base64 القياسي للفواتير الضريبية بدون أي حزم خارجية.
    /// </summary>
    public static class QrCodeGenerator
    {
        /// <summary>توليد سلسلة ZATCA TLV Base64 الرسمية (اسم البائع، الرقم الضريبي، التاريخ ISO-8601، الإجمالي، الضريبة)</summary>
        public static string BuildZatcaTlvBase64(string sellerName, string vatNumber, DateTime timestamp, decimal totalWithVat, decimal vatAmount)
        {
            using var ms = new MemoryStream();
            void WriteTag(byte tag, string value)
            {
                var bytes = Encoding.UTF8.GetBytes(value ?? string.Empty);
                if (bytes.Length > 255) bytes = bytes[..255];
                ms.WriteByte(tag);
                ms.WriteByte((byte)bytes.Length);
                ms.Write(bytes, 0, bytes.Length);
            }

            WriteTag(1, sellerName);
            WriteTag(2, string.IsNullOrWhiteSpace(vatNumber) ? "000000000000000" : vatNumber.Trim());
            WriteTag(3, timestamp.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
            WriteTag(4, totalWithVat.ToString("0.00", CultureInfo.InvariantCulture));
            WriteTag(5, vatAmount.ToString("0.00", CultureInfo.InvariantCulture));
            return Convert.ToBase64String(ms.ToArray());
        }

        /// <summary>رسم مصفوفة QR كصورة WPF عالية الدقة جاهزة للطباعة والـ PDF</summary>
        public static BitmapSource? RenderQrBitmap(string text, int pixelsPerModule = 4)
        {
            var matrix = Encode(text);
            if (matrix == null) return null;

            int size = matrix.GetLength(0);
            int quiet = 2;
            int total = (size + quiet * 2) * pixelsPerModule;

            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, total, total));
                for (int r = 0; r < size; r++)
                    for (int c = 0; c < size; c++)
                        if (matrix[r, c])
                            dc.DrawRectangle(Brushes.Black, null, new Rect((c + quiet) * pixelsPerModule, (r + quiet) * pixelsPerModule, pixelsPerModule, pixelsPerModule));
            }

            var rtb = new RenderTargetBitmap(total, total, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        // جداول الإصدارات 1..10 (مستوى تصحيح الأخطاء L)
        // (TotalCodewords, DataCodewords, EcPerBlock, NumBlocks1, DataPerBlock1, NumBlocks2, DataPerBlock2)
        private static readonly (int Total, int Data, int Ec, int B1, int D1, int B2, int D2)[] VersionSpecs =
        {
            default,
            (26, 19, 7, 1, 19, 0, 0),      // V1 (21x21)
            (44, 34, 10, 1, 34, 0, 0),     // V2 (25x25)
            (70, 55, 15, 1, 55, 0, 0),     // V3 (29x29)
            (100, 80, 20, 1, 80, 0, 0),    // V4 (33x33)
            (134, 108, 26, 1, 108, 0, 0),  // V5 (37x37)
            (172, 136, 18, 2, 68, 0, 0),   // V6 (41x41)
            (196, 156, 20, 2, 78, 0, 0),   // V7 (45x45)
            (242, 194, 24, 2, 97, 0, 0),   // V8 (49x49)
            (292, 232, 30, 2, 116, 0, 0),  // V9 (53x53)
            (346, 274, 18, 2, 68, 2, 69)   // V10 (57x57)
        };

        private static readonly int[][] AlignmentCoords =
        {
            Array.Empty<int>(),
            Array.Empty<int>(),
            new[] { 6, 18 },
            new[] { 6, 22 },
            new[] { 6, 26 },
            new[] { 6, 30 },
            new[] { 6, 34 },
            new[] { 6, 22, 38 },
            new[] { 6, 24, 42 },
            new[] { 6, 26, 46 },
            new[] { 6, 28, 50 }
        };

        // صيغة المعلومات لـ ECC=L (01) وقناع 0 (000) -> 01000 مع BCH وXOR 101010000010010 = 111011111000100
        private const int FormatInfoLMask0 = 0b111011111000100;

        private static readonly int[] VersionInfoBits =
        {
            0, 0, 0, 0, 0, 0, 0,
            0x07C94, // V7
            0x085BC, // V8
            0x09A99, // V9
            0x0A4D3  // V10
        };

        public static bool[,]? Encode(string text)
        {
            var payload = Encoding.UTF8.GetBytes(text ?? string.Empty);
            int version = -1;
            for (int v = 1; v <= 10; v++)
            {
                int ccBits = v <= 9 ? 8 : 16;
                int neededBytes = (4 + ccBits + payload.Length * 8 + 7) / 8;
                if (neededBytes <= VersionSpecs[v].Data) { version = v; break; }
            }
            if (version < 0) return null;

            var spec = VersionSpecs[version];
            var bits = new List<bool>(spec.Data * 8);

            void PushBits(int val, int count)
            {
                for (int i = count - 1; i >= 0; i--)
                    bits.Add(((val >> i) & 1) != 0);
            }

            // Byte mode indicator (0100) + character count
            PushBits(0b0100, 4);
            PushBits(payload.Length, version <= 9 ? 8 : 16);
            foreach (var b in payload) PushBits(b, 8);

            int maxDataBits = spec.Data * 8;
            int term = Math.Min(4, maxDataBits - bits.Count);
            PushBits(0, term);
            while (bits.Count % 8 != 0) bits.Add(false);

            byte[] padBytes = { 0xEC, 0x11 };
            int padIdx = 0;
            while (bits.Count < maxDataBits) { PushBits(padBytes[padIdx++ & 1], 8); }

            var dataCw = new byte[spec.Data];
            for (int i = 0; i < spec.Data; i++)
            {
                byte v = 0;
                for (int b = 0; b < 8; b++) v = (byte)((v << 1) | (bits[i * 8 + b] ? 1 : 0));
                dataCw[i] = v;
            }

            // تقسيم الكتل وحساب Reed-Solomon
            var dataBlocks = new List<byte[]>();
            var ecBlocks = new List<byte[]>();
            int offset = 0;
            for (int i = 0; i < spec.B1; i++)
            {
                var blk = dataCw[offset..(offset + spec.D1)];
                offset += spec.D1;
                dataBlocks.Add(blk);
                ecBlocks.Add(ComputeReedSolomon(blk, spec.Ec));
            }
            for (int i = 0; i < spec.B2; i++)
            {
                var blk = dataCw[offset..(offset + spec.D2)];
                offset += spec.D2;
                dataBlocks.Add(blk);
                ecBlocks.Add(ComputeReedSolomon(blk, spec.Ec));
            }

            // دمج (Interleaving) الكتل
            var finalCw = new List<byte>(spec.Total);
            int maxDataLen = Math.Max(spec.D1, spec.D2);
            for (int i = 0; i < maxDataLen; i++)
                foreach (var blk in dataBlocks)
                    if (i < blk.Length) finalCw.Add(blk[i]);
            for (int i = 0; i < spec.Ec; i++)
                foreach (var ec in ecBlocks)
                    finalCw.Add(ec[i]);

            int size = version * 4 + 17;
            var mod = new bool[size, size];
            var isFunc = new bool[size, size];

            void SetFunc(int r, int c, bool dark)
            {
                if (r < 0 || c < 0 || r >= size || c >= size) return;
                mod[r, c] = dark;
                isFunc[r, c] = true;
            }

            void DrawFinder(int tr, int tc)
            {
                for (int dr = -1; dr <= 7; dr++)
                    for (int dc = -1; dc <= 7; dc++)
                    {
                        int r = tr + dr, c = tc + dc;
                        if (r < 0 || c < 0 || r >= size || c >= size) continue;
                        bool dark = dr >= 0 && dr <= 6 && dc >= 0 && dc <= 6 &&
                                    (dr == 0 || dr == 6 || dc == 0 || dc == 6 || (dr >= 2 && dr <= 4 && dc >= 2 && dc <= 4));
                        SetFunc(r, c, dark);
                    }
            }

            DrawFinder(0, 0);
            DrawFinder(0, size - 7);
            DrawFinder(size - 7, 0);

            // Alignment patterns
            var al = AlignmentCoords[version];
            foreach (int ar in al)
            {
                foreach (int ac in al)
                {
                    if ((ar == 6 && ac == 6) || (ar == 6 && ac == size - 7) || (ar == size - 7 && ac == 6)) continue;
                    for (int dr = -2; dr <= 2; dr++)
                        for (int dc = -2; dc <= 2; dc++)
                            SetFunc(ar + dr, ac + dc, Math.Max(Math.Abs(dr), Math.Abs(dc)) != 1);
                }
            }

            // Timing patterns
            for (int i = 8; i < size - 8; i++)
            {
                SetFunc(6, i, i % 2 == 0);
                SetFunc(i, 6, i % 2 == 0);
            }

            // Dark module
            SetFunc(size - 8, 8, true);

            // Reserve format info cells & write ECC=L Mask=0
            for (int i = 0; i <= 5; i++) SetFunc(8, i, ((FormatInfoLMask0 >> (14 - i)) & 1) != 0);
            SetFunc(8, 7, ((FormatInfoLMask0 >> 8) & 1) != 0);
            SetFunc(8, 8, ((FormatInfoLMask0 >> 7) & 1) != 0);
            SetFunc(7, 8, ((FormatInfoLMask0 >> 6) & 1) != 0);
            for (int i = 0; i <= 5; i++) SetFunc(5 - i, 8, ((FormatInfoLMask0 >> (5 - i)) & 1) != 0);

            for (int i = 0; i < 7; i++) SetFunc(size - 1 - i, 8, ((FormatInfoLMask0 >> (14 - i)) & 1) != 0);
            for (int i = 0; i < 8; i++) SetFunc(8, size - 8 + i, ((FormatInfoLMask0 >> (7 - i)) & 1) != 0);

            // Version info (V7+)
            if (version >= 7)
            {
                int vBits = VersionInfoBits[version];
                for (int i = 0; i < 18; i++)
                {
                    bool dark = ((vBits >> i) & 1) != 0;
                    int a = size - 11 + (i % 3);
                    int b = i / 3;
                    SetFunc(a, b, dark);
                    SetFunc(b, a, dark);
                }
            }

            // وضع البيانات بطريقة الزجزاج مع تطبيق القناع 0: (r + c) % 2 == 0
            int bitIdx = 0;
            int totalDataBits = finalCw.Count * 8;
            bool upward = true;
            for (int col = size - 1; col >= 1; col -= 2)
            {
                if (col == 6) col--;
                for (int i = 0; i < size; i++)
                {
                    int row = upward ? (size - 1 - i) : i;
                    for (int dc = 0; dc < 2; dc++)
                    {
                        int c = col - dc;
                        if (isFunc[row, c]) continue;
                        bool bit = false;
                        if (bitIdx < totalDataBits)
                        {
                            bit = ((finalCw[bitIdx >> 3] >> (7 - (bitIdx & 7))) & 1) != 0;
                            bitIdx++;
                        }
                        if (((row + c) & 1) == 0) bit = !bit;
                        mod[row, c] = bit;
                    }
                }
                upward = !upward;
            }

            return mod;
        }

        private static byte[] ComputeReedSolomon(byte[] data, int ecCount)
        {
            var gen = new byte[ecCount + 1];
            gen[0] = 1;
            int root = 1;
            for (int i = 0; i < ecCount; i++)
            {
                for (int j = i + 1; j >= 1; j--)
                    gen[j] = (byte)(gen[j] ^ GfMul(gen[j - 1], (byte)root));
                root = GfMul((byte)root, 2);
            }

            var rem = new byte[ecCount];
            foreach (var b in data)
            {
                byte factor = (byte)(b ^ rem[0]);
                Array.Copy(rem, 1, rem, 0, ecCount - 1);
                rem[ecCount - 1] = 0;
                for (int j = 0; j < ecCount; j++)
                    rem[j] = (byte)(rem[j] ^ GfMul(gen[j + 1], factor));
            }
            return rem;
        }

        private static byte GfMul(byte a, byte b)
        {
            int p = 0;
            int x = a, y = b;
            for (int i = 0; i < 8; i++)
            {
                if ((y & 1) != 0) p ^= x;
                bool hi = (x & 0x80) != 0;
                x = (x << 1) & 0xFF;
                if (hi) x ^= 0x1D; // x^8 + x^4 + x^3 + x^2 + 1 (0x11D)
                y >>= 1;
            }
            return (byte)p;
        }
    }
}
