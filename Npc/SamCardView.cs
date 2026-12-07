using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MyFirstMod.Npc
{
    /// <summary>
    /// 双击名片时放大。做法和枪匠模组的 Vex 名片一样：
    /// 复制原版「革命者名片」那张全屏纸片，把图换成山姆高的立绘，点一下关闭。
    /// </summary>
    internal static class SamCardView
    {
        private static GameObject view;
        private static UnityAction closeAction;

        public static void Open(string modId)
        {
            object paper = PaperUIManager.Instance;
            if (paper == null)
            {
                return;
            }
            try
            {
                if (view == null)
                {
                    Build(modId, paper);
                }
                if (view == null)
                {
                    return;
                }
                view.SetActive(true);
                view.transform.SetAsLastSibling();
                Play(paper, "audioSourcePickup");
            }
            catch (Exception ex)
            {
                ModEntry.Instance?.Log?.Log("Sam card view failed: " + ex.Message);
            }
        }

        private static void Close()
        {
            if (view == null)
            {
                return;
            }
            view.SetActive(false);
            Play(PaperUIManager.Instance, "audioSourceDrop");
        }

        private static void Build(string modId, object paper)
        {
            GameObject template = paper.GetType().GetField("cardRev")?.GetValue(paper) as GameObject;
            // 单独画的放大名片。不能拿背包里那张 32×16 的小图去乘纸片尺寸，否则纸片会被缩没。
            Sprite art = CustomUIManager.Instance?.GetModSprite(modId, "sam_gao_card_view", true);
            if (template == null || art == null)
            {
                ModEntry.Instance?.Log?.Log("Sam card view missing template or sam_gao_npc_full.");
                return;
            }

            view = UnityEngine.Object.Instantiate(template, template.transform.parent, false);
            view.name = "SamGaoCard";
            view.SetActive(false);

            foreach (Image image in view.GetComponentsInChildren<Image>(true))
            {
                if (image.sprite == null || image.sprite.name.IndexOf("card", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }
                RectTransform rect = image.rectTransform;
                // 原版纸片框已经是放大尺寸。小图会把这个框乘小，这里固定成放大名片的大小。
                if (rect.sizeDelta.x < 240f)
                {
                    rect.sizeDelta = new Vector2(320f, 200f);
                }
                image.preserveAspect = true;
                image.sprite = art;
            }

            foreach (TMP_Text label in view.GetComponentsInChildren<TMP_Text>(true))
            {
                label.text = "";
                label.gameObject.SetActive(false);
            }

            if (closeAction == null)
            {
                closeAction = Close;
            }
            Button[] buttons = view.GetComponentsInChildren<Button>(true);
            if (buttons.Length == 0)
            {
                Button button = view.AddComponent<Button>();
                button.onClick.AddListener(closeAction);
                return;
            }
            foreach (Button button in buttons)
            {
                button.onClick = new Button.ButtonClickedEvent();
                button.onClick.AddListener(closeAction);
            }
        }

        /// <summary>PaperUIManager 上的音源是 AudioSource，工程没引用 Audio 模块，用反射播放。</summary>
        private static void Play(object paper, string fieldName)
        {
            if (paper == null)
            {
                return;
            }
            object source = paper.GetType().GetField(fieldName)?.GetValue(paper);
            source?.GetType().GetMethod("Play", Type.EmptyTypes)?.Invoke(source, null);
        }
    }
}
