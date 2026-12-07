using System;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MyFirstMod.UI
{
    /// <summary>
    /// 给原生配置面板（ModConfigWindow）的滑条旁边补一个数字输入框，
    /// 让玩家能直接看到/输入当前值，而不是靠滑条位置猜。
    ///
    /// 做法：对私有静态方法 BuildEntry 挂 Prefix，
    /// 只在“带范围的数值项”上拦截并自己画这一行，其余项（开关 / 下拉 / 文本）原样交给原版。
    /// 数值项的滑条 ID 仍保持 entry.Key，所以原版的 Apply / Reset 读取逻辑完全不用改，
    /// 输入框只是滑条的第二种输入方式。
    ///
    /// 为什么手动 Patch 而不用 [HarmonyPatch] 特性：
    /// 加载器在 PatchAll 失败时会把整个模组判为加载失败（OnEnable 都跑不到）。
    /// 这里改成手动挂载 + try/catch：即使游戏更新改了方法名，也只是没有输入框，
    /// 配置面板、物品、机器全部照常工作。
    /// </summary>
    internal static class ConfigNumberFieldPatch
    {
        private const string HarmonyId = "counterfeit_press.config_number_field";

        // 原版滑条宽 224；这里挤出一部分给输入框，保证整行总宽不变，避免窗口横向溢出
        private const float SliderWidth = 156f;
        private const float InputWidth = 60f;

        private static Harmony harmony;
        private static MethodInfo prefixMethod;

        /// <summary>在 OnEnable 里调用。失败只打警告，不影响模组其它功能。</summary>
        public static bool TryInstall()
        {
            if (harmony != null)
            {
                return true;
            }

            try
            {
                MethodInfo target = typeof(ModConfigWindow).GetMethod("BuildEntry",
                    BindingFlags.NonPublic | BindingFlags.Static);
                if (target == null)
                {
                    Debug.LogWarning("[地下印钞] 未找到 ModConfigWindow.BuildEntry，配置数值输入框未启用（配置面板仍可用）");
                    return false;
                }

                if (prefixMethod == null)
                {
                    prefixMethod = typeof(ConfigNumberFieldPatch).GetMethod(nameof(Prefix),
                        BindingFlags.NonPublic | BindingFlags.Static);
                }

                Harmony instance = new Harmony(HarmonyId);
                instance.Patch(target, prefix: new HarmonyMethod(prefixMethod));
                harmony = instance;

                Debug.Log("[地下印钞] 配置数值输入框已挂载（BuildEntry）");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[地下印钞] 配置数值输入框挂载失败，已退回原版滑条：" + e);
                return false;
            }
        }

        /// <summary>在 OnDisable 里调用，配合加载器的卸载流程。</summary>
        public static void Uninstall()
        {
            if (harmony == null)
            {
                return;
            }
            try
            {
                harmony.UnpatchAll(HarmonyId);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[地下印钞] 配置数值输入框卸载失败：" + e);
            }
            harmony = null;
        }

        /// <summary>返回 false 表示跳过原版 BuildEntry，本行已由我们画完。</summary>
        private static bool Prefix(CustomUIBuilder b, ModConfig config, ConfigEntry entry)
        {
            if (entry == null || !entry.HasRange || !IsNumber(entry.ValueType))
            {
                return true;
            }

            // 先把可能失败的准备工作做完（标签求值、提示注册、取初始值），
            // 万一标签函数抛异常可以直接退回原版行，不会留下半行残骸。
            string label;
            string initialText;
            try
            {
                label = BuildLabel(config, entry);
                initialText = FormatValue(entry.BoxedValue, IsWholeNumber(entry));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[地下印钞] 配置项 '" + entry.Key + "' 的数值输入框构建失败，已退回原版滑条：" + e);
                return true;
            }

            // 参数名必须与原版 BuildEntry 的形参同名（b / config / entry），
            // Harmony 优先按名字绑定，名字不一致时行为会依赖类型回退，容易留下隐患
            b.BeginRow(4f, TextAnchor.MiddleLeft);
            b.AddLabel(label, "label_" + entry.Key);
            b.AddFlexibleSpace();

            b.AddSlider(entry.Min, entry.Max,
                Convert.ToSingle(entry.BoxedValue, CultureInfo.InvariantCulture),
                null, IsWholeNumber(entry), entry.Key);
            b.Last.SetFixedWidth(SliderWidth);
            CustomUIElement sliderElement = b.Last;

            b.AddInput("", initialText, null, entry.Key + "__num");
            b.Last.SetFixedWidth(InputWidth);
            CustomUIElement inputElement = b.Last;

            b.End();

            ConfigNumberSync.Attach(sliderElement, inputElement, entry.Min, entry.Max, IsWholeNumber(entry));
            return false;
        }

        /// <summary>复刻原版的标签与信息图标：tooltip 通过 "modcfg:" 链接注册，悬停显示。</summary>
        private static string BuildLabel(ModConfig config, ConfigEntry entry)
        {
            string label = entry.Label != null ? entry.Label() : null;
            if (string.IsNullOrEmpty(label))
            {
                label = entry.Key;
            }
            if (entry.Tooltip != null)
            {
                string linkId = "modcfg:" + config.ModId + ":" + entry.Key;
                TMPIconHover.CustomLinks[linkId] = entry.Tooltip;
                label = label + " <link=\"" + linkId + "\"><sprite name=\"info\" tint=1></link>";
            }
            return label;
        }

        private static bool IsNumber(Type type)
        {
            return type == typeof(int) || type == typeof(float);
        }

        /// <summary>int 值走整数滑条与整数输入框，float 保留小数。</summary>
        private static bool IsWholeNumber(ConfigEntry entry)
        {
            return entry.ValueType == typeof(int);
        }

        internal static string FormatValue(object value, bool wholeNumber)
        {
            if (value == null)
            {
                return "";
            }
            if (wholeNumber)
            {
                return Mathf.RoundToInt(Convert.ToSingle(value, CultureInfo.InvariantCulture))
                    .ToString(CultureInfo.InvariantCulture);
            }
            return Convert.ToSingle(value, CultureInfo.InvariantCulture)
                .ToString("0.##", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// 滑条与数字输入框的双向同步：
    /// - 滑条被拖动、被“应用”回写、被“恢复默认”回写时，输入框跟着刷新；
    /// - 在输入框回车确认时，把数值夹到 [min,max] 后写回滑条。
    ///
    /// 用每帧轮询而不是只挂事件，是因为原版的 SetFloat / SetValueWithoutNotify
    /// 不会触发 onValueChanged（拖拽和“应用”“恢复默认”走的正是这条静默路径）。
    /// 轮询只在配置面板打开时存在，行数只有几十行，开销可以忽略。
    /// </summary>
    internal sealed class ConfigNumberSync : MonoBehaviour
    {
        private Slider slider;
        private TMP_InputField inputField;
        private float minValue;
        private float maxValue;
        private bool wholeNumber;

        public static void Attach(CustomUIElement sliderElement, CustomUIElement inputElement,
            float min, float max, bool wholeNumber)
        {
            if (sliderElement == null || inputElement == null ||
                sliderElement.slider == null || inputElement.input == null)
            {
                return;
            }

            ConfigNumberSync sync = inputElement.input.gameObject.AddComponent<ConfigNumberSync>();
            sync.slider = sliderElement.slider;
            sync.inputField = inputElement.input;
            sync.minValue = min;
            sync.maxValue = max;
            sync.wholeNumber = wholeNumber;

            if (wholeNumber)
            {
                sync.inputField.contentType = TMP_InputField.ContentType.IntegerNumber;
            }
            sync.inputField.onEndEdit.AddListener(sync.CommitInput);
        }

        private void Update()
        {
            if (slider == null || inputField == null)
            {
                return;
            }
            // 玩家正在输入时不要抢字，否则光标位置和未完成的输入会被覆盖
            if (inputField.isFocused)
            {
                return;
            }

            string expected = ConfigNumberFieldPatch.FormatValue(slider.value, wholeNumber);
            if (inputField.text != expected)
            {
                inputField.SetTextWithoutNotify(expected);
            }
        }

        /// <summary>回车/失焦提交：越界直接夹到范围内，非法输入则退回当前滑条值。</summary>
        private void CommitInput(string rawText)
        {
            if (slider == null || inputField == null)
            {
                return;
            }

            float parsed;
            if (!float.TryParse(rawText, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
            {
                parsed = slider.value;
            }
            if (wholeNumber)
            {
                parsed = Mathf.Round(parsed);
            }
            parsed = Mathf.Clamp(parsed, minValue, maxValue);

            slider.SetValueWithoutNotify(parsed);
            // 立刻把文字归一化（比如输入 "700.9" 会显示回 "700"），不触发滑条事件
            inputField.SetTextWithoutNotify(ConfigNumberFieldPatch.FormatValue(parsed, wholeNumber));
        }
    }
}
