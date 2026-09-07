using UnityEngine;

namespace kgsh.extensions
{
    public static class ColorEx
    {
        /// <summary>
        /// Color를 Hex 문자열로 변환합니다.
        /// </summary>
        /// <param name="color">변환할 Color 값</param>
        /// <returns>Hex 문자열로 변환된 결과</returns>
        public static string ToHexString(this Color color)
        {
            return "#" + ColorUtility.ToHtmlStringRGB(color);
        }

        /// <summary>
        /// Color를 그레이스케일로 변환합니다.
        /// <para>복구 불가능한 변환이므로, 원본 Color를 유지하고 싶다면 별도의 Color 변수에 저장 후 사용하세요.</para>
        /// </summary>
        /// <param name="color">변환할 Color 값</param>
        /// <returns>그레이스케일로 변환된 Color 값</returns>
        public static Color Grayscale(this Color color)
        {
            float gray = color.r * 0.299f + color.g * 0.587f + color.b * 0.114f;
            return new Color(gray, gray, gray, color.a);
        }
    }
}