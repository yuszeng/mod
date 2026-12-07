using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

namespace MyFirstMod.UI
{
    /// <summary>
    /// 固定宽度、按宽度手工折行的机器状态文本。
    ///
    /// 为什么不能直接用原版 <c>MachineryText</c>：
    /// 它的宽度 = max(文本自然宽度, 面板回传的宽度)，因此状态文字一变长就会把
    /// 状态面板撑宽，进而把整排面板（整个机器窗口）横向撑开；
    /// 更糟的是面板会把撑开后的宽度再回传给文本，下次取 max 时宽度只增不减，
    /// 玩家连点几次「打包」就会看到窗口一次比一次宽。
    ///
    /// 这里改成：宽度恒等于构造时给的像素宽（比 10 格网格窄，状态栏不抢横向空间），
    /// 超宽的文字由自己按像素宽度折行，只会增加高度、绝不影响窗口宽度；
    /// 并且忽略外部 ResizePixels 传来的宽度，从根上断掉“宽度回传 → 再撑大”的循环。
    ///
    /// 为什么要手工折行而不是开 TMP 的 enableWordWrapping：
    /// 长串中文没有空格，TMP 只按空格断词时会把整句当成一个词排成一行（不折行），
    /// 宽度依旧按自然宽度撑出去 —— 这正是“状态栏还是有点宽”的原因。
    /// </summary>
    internal sealed class FixedWidthMachineryText : MachineryWidget
    {
        /// <summary>
        /// 标准宽度：8 格（8 × 16 px）。比材料/产出区（10 格）窄一截，
        /// 视觉上状态栏不会和网格抢宽度；文字再多也只会往下长。
        /// </summary>
        public const int StandardWidth = 128;

        private readonly TreeNodeRender host;

        private readonly TreeNodeRender textNode;

        /// <summary>固定宽度（像素）。</summary>
        private readonly int fixedWidth;

        private readonly int minHeight;

        /// <summary>单个字符的像素宽度缓存：字体固定，同一个字量一次就够（含中文标点）。</summary>
        private readonly Dictionary<char, int> charWidths = new Dictionary<char, int>();

        private readonly StringBuilder wrapBuilder = new StringBuilder();

        public FixedWidthMachineryText(int widthPixels, int fontSize = 6, int minHeight = 10)
        {
            fixedWidth = Mathf.Max(1, widthPixels);
            this.minHeight = Mathf.Max(1, minHeight);

            host = TreeNodeRender.Instantiate(this, "FixedWidthMachineryText");
            textNode = TreeNodeRender.InstantiateText().SetParent(host);
            MachineryStyle.InitText(textNode, fontSize, MachineryStyle.BODY_TEXT,
                HorizontalAlignmentOptions.Center, uppercase: true);

            // 手工折行已经保证每行放得下，这里再开一次自动换行做兜底
            textNode.text.enableWordWrapping = true;
            textNode.text.overflowMode = TextOverflowModes.Overflow;

            // 把锚点钉在左上角：TMP 量宽度读的是 RectTransform 的实际矩形，
            // 只有锚点不拉伸时 sizeDelta 才等于真实宽度。
            PinTopLeft(textNode.rectTransform);
            PinTopLeft(host.rectTransform);

            Validate();
        }

        private static void PinTopLeft(RectTransform rect)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
        }

        public bool canResize => false;

        public int widthPixels { get; private set; }

        public int heightPixels { get; private set; }

        public TreeNodeRender handler => host;

        public RectTransform rectTransform => host.rectTransform;

        public TreeNodeRender inner => host;

        /// <summary>不参与父级“拉伸到同宽”：宽度由我们自己定，避免再被撑开。</summary>
        public bool fillWidth => false;

        public string GetText()
        {
            return textNode.text.text;
        }

        public void SetText(string text)
        {
            textNode.text.text = WrapToWidth(text ?? string.Empty);
            Validate();

            // 行数变了高度就变了，让所在窗口按固定宽度重排一次
            host.FindParentWindow()?.Validate();
        }

        public void Validate()
        {
            widthPixels = fixedWidth;

            // 先按固定宽度摆好，量出来的高度才是“按这个宽度折行后的高度”
            MachineryStyle.Place(textNode, 0, 0, widthPixels, minHeight);
            textNode.text.ForceMeshUpdate();
            heightPixels = Mathf.Max(minHeight, Mathf.CeilToInt(textNode.text.preferredHeight));

            MachineryStyle.Place(textNode, 0, 0, widthPixels, heightPixels);
        }

        /// <summary>按像素宽度手工折行（中文逐字可断，不需要空格）。</summary>
        private string WrapToWidth(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }
            // 带富文本标签时不做手工折行：逐字切断会把 <color=...> 这类标签拦腰截断
            if (text.IndexOf('<') >= 0)
            {
                return text;
            }

            wrapBuilder.Clear();
            string[] paragraphs = text.Split('\n');
            for (int index = 0; index < paragraphs.Length; index++)
            {
                if (index > 0)
                {
                    wrapBuilder.Append('\n');
                }
                AppendParagraph(paragraphs[index]);
            }
            return wrapBuilder.ToString();
        }

        private void AppendParagraph(string paragraph)
        {
            if (string.IsNullOrEmpty(paragraph))
            {
                return;
            }
            int lineWidth = 0;
            foreach (char character in paragraph)
            {
                int charWidth = MeasureChar(character);
                if (lineWidth > 0 && lineWidth + charWidth > fixedWidth)
                {
                    wrapBuilder.Append('\n');
                    lineWidth = 0;
                    // 折行后行首的空白丢掉，避免出现缩进
                    if (character == ' ')
                    {
                        continue;
                    }
                }
                wrapBuilder.Append(character);
                lineWidth += charWidth;
            }
        }

        /// <summary>量一个字符占的像素宽（结果缓存，避免每行重复测量）。</summary>
        private int MeasureChar(char character)
        {
            if (charWidths.TryGetValue(character, out int cached))
            {
                return cached;
            }
            float measured = textNode.text.GetPreferredValues(character.ToString()).x;
            int pixels = Mathf.Max(1, Mathf.CeilToInt(measured));
            charWidths[character] = pixels;
            return pixels;
        }

        /// <summary>外部（面板/堆栈）请求改尺寸时忽略宽高，只按自己的固定宽度重算。</summary>
        public void ResizePixels(int width, int height)
        {
            Validate();
        }

        public int WidthPixelsClamp(int width)
        {
            return widthPixels;
        }

        public int HeightPixelsClamp(int height)
        {
            return heightPixels;
        }

        public int XClamp(int x)
        {
            return 0;
        }

        public int YClamp(int y)
        {
            return 0;
        }

        public bool Attach(PixelElement element)
        {
            return false;
        }

        public bool Detach(PixelElement element)
        {
            return false;
        }
    }
}
