using System;
using kgsh.debug.log;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace kgsh.extensions
{
    public static class StringEx
    {
        /// <summary>
        /// 문자열에서 숫자만 추출하여 int 배열로 반환합니다.
        /// </summary>
        /// <param name="txt">대상 문자열</param>
        /// <returns>숫자만 추출된 int 배열</returns>
        public static int[] GetDigitNumber(this string txt)
        {
            List<int> digits = new List<int>();
            foreach (char c in txt)
            {
                if (char.IsDigit(c))
                {
                    digits.Add(c - '0');
                }
            }
            return digits.ToArray();
        }

        /// <summary>
        /// StringBuilder를 문자열로 변환합니다.
        /// </summary>
        /// <param name="sb">대상 StringBuilder</param>
        /// <returns>문자열로 변환된 결과</returns>
        public static string GetString(this StringBuilder sb)
        {
            return sb.ToString();
        }

        /// <summary>
        /// 문자열 끝의 "(Clone)"을 제거합니다.
        /// </summary>
        /// <param name="txt">대상 문자열</param>
        /// <returns>"(Clone)"이 제거된 문자열</returns>
        public static string RemoveClone(this string txt)
        {
            int totalSize = txt.Length;
            string converted = txt.Substring(0, totalSize - 7);
            return converted;
        }

        /// <summary>
        /// 특정 문자열 A 이후의 문자열을 반환합니다.
        /// </summary>
        /// <param name="txt">대상 문자열</param>
        /// <param name="target">시작 문자열</param>
        /// <returns>시작 문자열 이후의 문자열</returns>
        public static string GetAtoFinishInString(this string txt, string target)
        {
            if (txt.Contains(target))
            {
                int index = txt.IndexOf(target, StringComparison.Ordinal);
                string converted = txt.Substring(index + 1, 1);
                return converted;
            }
            else
            {
                DebugMng.I.D($"특정 문자열 찾기 실패 : {txt}");
                return null;
            }
        }

        /// <summary>
        /// 특정 문자열 A와 B 사이의 문자열을 반환합니다.
        /// </summary>
        /// <param name="txt">대상 문자열</param>
        /// <param name="targetA">시작 문자열</param>
        /// <param name="targetB">끝 문자열</param>
        /// <returns>시작 문자열과 끝 문자열 사이의 문자열</returns>
        public static string GetAtoBInString(this string txt, string targetA, string targetB)
        {
            if (txt.Contains(targetA) && txt.Contains(targetB))
            {
                int indexA = txt.IndexOf(targetA, StringComparison.Ordinal);
                int indexB = txt.IndexOf(targetB, StringComparison.Ordinal);
                string converted = txt.Substring(indexA + 1, indexB - indexA - 1);
                return converted;
            }
            else
            {
                DebugMng.I.D($"특정 문자열 찾기 실패 : {txt}");
                return null;
            }
        }

        /// <summary>
        /// 문자열(색상코드)을 Color로 변환합니다. 변환에 실패하면 흰색(Color.white)을 반환합니다.
        /// </summary>
        /// <param name="hex">색상 코드 문자열</param>
        /// <returns>변환된 Color 값</returns>
        public static Color ToColor(this string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out var color) ? color : Color.white;
        }
    }
}
