using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace HorrorGame.Core
{
    /// <summary>
    /// 主角阅读障碍动态解码工具：
    /// 根据当前认知清晰度（ReadingClarity）与固定随机种子，将未识别汉字按稳定哈希替换为复古乱码符号，
    /// 并保留标点符号、数字及核心情绪关键词。
    /// </summary>
    public static class TextGlitchDecoder
    {
        private static readonly char[] GlitchGlyphs = { '█', '▓', '░', '?', '#' };

        /// <summary>
        /// 即使在低认知清晰度下也始终保留识别的关键情绪/惊悚词汇。
        /// </summary>
        public static readonly string[] DefaultPreservedKeywords =
        {
            "怪物",
            "滚出去",
            "疯子",
            "锁门",
            "黑影",
            "断药",
            "被害妄想",
            "别怕"
        };

        /// <summary>
        /// 基于 FNV-1a 32 位哈希为字符串生成跨运行稳定的整数种子。
        /// </summary>
        public static int ComputeStableSeed(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return 0x51F2A3C7;
            }

            unchecked
            {
                const uint fnvOffset = 2166136261u;
                const uint fnvPrime = 16777619u;
                uint hash = fnvOffset;
                for (int i = 0; i < key.Length; i++)
                {
                    hash ^= key[i];
                    hash *= fnvPrime;
                }
                return (int)hash;
            }
        }

        /// <summary>
        /// 按指定认知清晰度与固定种子对文本执行乱码遮罩解码。
        /// 同一文本与相同清晰度下乱码位置固定；清晰度提升时已解锁汉字保持清晰。
        /// </summary>
        public static string Decode(
            string sourceText,
            float readingClarity,
            int seed,
            IReadOnlyList<string> extraPreservedKeywords = null)
        {
            if (string.IsNullOrEmpty(sourceText))
            {
                return string.Empty;
            }

            float clarity = Mathf.Clamp01(readingClarity);
            if (clarity >= 0.999f)
            {
                return sourceText;
            }

            int length = sourceText.Length;
            bool[] preservedMask = new bool[length];

            MarkPreservedKeywords(sourceText, preservedMask, DefaultPreservedKeywords);
            if (extraPreservedKeywords != null && extraPreservedKeywords.Count > 0)
            {
                MarkPreservedKeywords(sourceText, preservedMask, extraPreservedKeywords);
            }

            StringBuilder builder = new StringBuilder(length);
            for (int i = 0; i < length; i++)
            {
                char ch = sourceText[i];
                if (preservedMask[i] || !IsCjkIdeograph(ch))
                {
                    builder.Append(ch);
                    continue;
                }

                uint h = MixHash(seed, i);
                float threshold = (h & 0x00FFFFFFu) / 16777216f;
                if (threshold < clarity)
                {
                    builder.Append(ch);
                }
                else
                {
                    int glyphIndex = (int)((h >> 24) % (uint)GlitchGlyphs.Length);
                    builder.Append(GlitchGlyphs[glyphIndex]);
                }
            }

            return builder.ToString();
        }

        private static void MarkPreservedKeywords(string sourceText, bool[] preservedMask, IReadOnlyList<string> keywords)
        {
            for (int k = 0; k < keywords.Count; k++)
            {
                string keyword = keywords[k];
                if (string.IsNullOrEmpty(keyword))
                {
                    continue;
                }

                int searchIndex = 0;
                while (searchIndex <= sourceText.Length - keyword.Length)
                {
                    int foundIndex = sourceText.IndexOf(keyword, searchIndex, StringComparison.Ordinal);
                    if (foundIndex < 0)
                    {
                        break;
                    }

                    for (int j = 0; j < keyword.Length; j++)
                    {
                        preservedMask[foundIndex + j] = true;
                    }

                    searchIndex = foundIndex + keyword.Length;
                }
            }
        }

        private static bool IsCjkIdeograph(char c)
        {
            return (c >= '\u4E00' && c <= '\u9FFF') || (c >= '\u3400' && c <= '\u4DBF');
        }

        private static uint MixHash(int seed, int index)
        {
            unchecked
            {
                uint x = (uint)seed ^ ((uint)(index + 1) * 0x9E3779B9u);
                x ^= x >> 16;
                x *= 0x85EBCA6Bu;
                x ^= x >> 13;
                x *= 0xC2B2AE35u;
                x ^= x >> 16;
                return x;
            }
        }
    }
}
