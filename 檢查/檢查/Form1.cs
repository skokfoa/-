using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace 檢查
{
    public partial class Form1 : Form
    {
        public Form1()
        {
            InitializeComponent();
            richTextBox1.HideSelection = false;
            richTextBox2.HideSelection = false;
        }


        private void 標準ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            using (var ofd = new OpenFileDialog { Filter = "所有檔案|*.*" })
            {
                if (ofd.ShowDialog() == DialogResult.OK)
                {
                    using (var reader = new StreamReader(ofd.FileName, Encoding.UTF8, true))
                        richTextBox1.Text = reader.ReadToEnd();
                }
            }
        }

        private void 檢查ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            using (var ofd = new OpenFileDialog { Filter = "所有檔案|*.*" })
            {
                if (ofd.ShowDialog() == DialogResult.OK)
                {
                    using (var reader = new StreamReader(ofd.FileName, Encoding.UTF8, true))
                        richTextBox2.Text = reader.ReadToEnd();
                }
            }
        }


        private void button1_Click(object sender, EventArgs e)
        {
            SmartAlignAndHighlight(richTextBox1, richTextBox2, ignoreCase: false);
        }

        private void SmartAlignAndHighlight(RichTextBox left, RichTextBox right, bool ignoreCase)
        {
            string A = left.Text, B = right.Text;
            if (ignoreCase) { A = A.ToUpperInvariant(); B = B.ToUpperInvariant(); }

            ClearHighlight(left);
            ClearHighlight(right);

            // 1) 過濾非空白字元，保留原字元索引映射
            var fa = FilterNonWs(A);
            var fb = FilterNonWs(B);

            // 2) 取得 LCS 對齊（回傳配對索引）
            var matches = LcsMatches(A, B, fa, fb);

            // 3) 依配對結果把「未對齊區」標色
            int ai = 0, bi = 0; // 在過濾後序列上的游標
            foreach (var (ma, mb) in matches)
            {
                PaintBetween(left, A, fa, ai, ma, Color.LightGoldenrodYellow); // 左邊多出(右邊少打)
                PaintBetween(right, B, fb, bi, mb, Color.IndianRed);            // 右邊多打

                // 若此對齊點兩邊字不同（理論上相同；但若你改了相等條件，可在這裡處理替換）
                ai = ma + 1;
                bi = mb + 1;
            }
            // 尾端殘餘
            PaintBetween(left, A, fa, ai, fa.Count, Color.LightGoldenrodYellow);
            PaintBetween(right, B, fb, bi, fb.Count, Color.Gainsboro);

            // 4) 可選：把「兩邊都有但對齊不一致」的段落上紅色（替換）
            // 如果你希望把「同一段同時有缺又有多」視為替換，啟用下方輔助：
            PaintReplacements(left, right, A, B, fa, fb, matches, Color.MistyRose);
        }

        // ======= 工具函式 =======

        // 把非空白字元的原始索引收集起來
        private static List<int> FilterNonWs(string s)
        {
            var list = new List<int>(s.Length);
            for (int i = 0; i < s.Length; i++)
                if (!char.IsWhiteSpace(s[i])) list.Add(i);
            return list;
        }

        // LCS：回傳 (faIndex, fbIndex) 的已對齊配對（依序）
        private static List<(int a, int b)> LcsMatches(string A, string B, List<int> fa, List<int> fb)
        {
            int n = fa.Count, m = fb.Count;
            var dp = new int[n + 1, m + 1];

            for (int i = n - 1; i >= 0; i--)
                for (int j = m - 1; j >= 0; j--)
                {
                    char ca = A[fa[i]], cb = B[fb[j]];
                    dp[i, j] = (ca == cb) ? 1 + dp[i + 1, j + 1]
                                          : Math.Max(dp[i + 1, j], dp[i, j + 1]);
                }

            // 回溯
            var res = new List<(int, int)>();
            int x = 0, y = 0;
            while (x < n && y < m)
            {
                if (A[fa[x]] == B[fb[y]])
                {
                    res.Add((x, y));
                    x++; y++;
                }
                else if (dp[x + 1, y] >= dp[x, y + 1]) x++;
                else y++;
            }
            return res;
        }

        // 在過濾索引區間 [start, end) 轉成原字串連續區間並上色
        private static void PaintBetween(RichTextBox rtb, string src, List<int> filtIdx,
                                         int start, int end, Color color)
        {
            if (start >= end) return;
            int s = filtIdx[start];
            int e = (end < filtIdx.Count) ? filtIdx[end] : src.Length; // 到下一個非空白前的位置
                                                                       // 擴充到「完整字串連續範圍」：含中間的空白，讓視覺更連續
            int len = Math.Max(0, e - s);
            if (len > 0)
            {
                rtb.Select(s, len);
                rtb.SelectionBackColor = color;
            }
        }

        // 可選：把兩邊同一段同時存在但內容不同的區域上「替換色」
        private static void PaintReplacements(RichTextBox left, RichTextBox right,
            string A, string B, List<int> fa, List<int> fb, List<(int a, int b)> matches, Color color)
        {
            // 走訪相鄰配對間的 gap，同時兩邊 gap 都 >0 視為替換
            int ai = 0, bi = 0;
            foreach (var (ma, mb) in matches)
            {
                if (ma > ai && mb > bi)
                {
                    // 左 gap
                    int ls = fa[ai];
                    int le = (ma < fa.Count) ? fa[ma] : A.Length;
                    // 右 gap
                    int rs = fb[bi];
                    int re = (mb < fb.Count) ? fb[mb] : B.Length;

                    if (le > ls) { left.Select(ls, le - ls); left.SelectionBackColor = color; }
                    if (re > rs) { right.Select(rs, re - rs); right.SelectionBackColor = color; }
                }
                ai = ma + 1;
                bi = mb + 1;
            }
            // 尾端不用在這裡處理，已由 PaintBetween 上了多/少色
        }

        // 你已有的清理
        private static void ClearHighlight(RichTextBox rtb)
        {
            int s = rtb.SelectionStart, l = rtb.SelectionLength;
            rtb.SelectAll();
            rtb.SelectionBackColor = Color.White;
            rtb.Select(s, l);
        }
    }
}
