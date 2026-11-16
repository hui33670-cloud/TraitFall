using UnityEditor;
using UnityEngine;

/// <summary>
/// Shader property drawer: shows a Vector property as a two-handle range slider.
/// Usage in a shader:  [MinMaxSlider(0.0, 5.0)] _MyRange ("My Range", Vector) = (1, 2, 0, 0)
/// The range is stored in x (min) and y (max).
/// </summary>
public class MinMaxSliderDrawer : MaterialPropertyDrawer
{
    const float FieldWidth = 44f;
    const float Gap = 4f;
    const float MinSliderWidth = 60f;

    readonly float _limitMin;
    readonly float _limitMax;

    public MinMaxSliderDrawer(float limitMin, float limitMax)
    {
        _limitMin = limitMin;
        _limitMax = limitMax;
    }

    // Material inspector reserves most of the row for the label, so compute our own split.
    static float LabelWidth(float totalWidth) => Mathf.Clamp(totalWidth * 0.4f, 80f, 220f);

    static bool UseTwoLines(float totalWidth) =>
        totalWidth - LabelWidth(totalWidth) < FieldWidth * 2f + Gap * 2f + MinSliderWidth;

    public override float GetPropertyHeight(MaterialProperty prop, string label, MaterialEditor editor)
    {
        float w = EditorGUIUtility.currentViewWidth - 40f;
        float line = EditorGUIUtility.singleLineHeight;
        return UseTwoLines(w) ? line * 2f + EditorGUIUtility.standardVerticalSpacing : line;
    }

    public override void OnGUI(Rect position, MaterialProperty prop, GUIContent label, MaterialEditor editor)
    {
        if (prop.propertyType != UnityEngine.Rendering.ShaderPropertyType.Vector)
        {
            EditorGUI.LabelField(position, label.text, "MinMaxSlider needs a Vector property");
            return;
        }

        float line = EditorGUIUtility.singleLineHeight;
        Rect controls;
        int indent = EditorGUI.indentLevel;

        if (UseTwoLines(position.width))
        {
            // label on the first line, controls on the second (full width)
            EditorGUI.LabelField(new Rect(position.x, position.y, position.width, line), label);
            EditorGUI.indentLevel++;
            controls = EditorGUI.IndentedRect(new Rect(position.x, position.y + line + EditorGUIUtility.standardVerticalSpacing, position.width, line));
            EditorGUI.indentLevel = indent;
        }
        else
        {
            float lw = LabelWidth(position.width);
            EditorGUI.LabelField(new Rect(position.x, position.y, lw, line), label);
            controls = new Rect(position.x + lw, position.y, position.width - lw, line);
        }

        Vector4 v = prop.vectorValue;
        float min = v.x, max = v.y;

        EditorGUI.showMixedValue = prop.hasMixedValue;
        EditorGUI.BeginChangeCheck();
        EditorGUI.indentLevel = 0;

        Rect minRect = new Rect(controls.x, controls.y, FieldWidth, line);
        Rect maxRect = new Rect(controls.xMax - FieldWidth, controls.y, FieldWidth, line);
        Rect sliderRect = new Rect(minRect.xMax + Gap, controls.y, Mathf.Max(0f, maxRect.x - Gap - (minRect.xMax + Gap)), line);

        min = EditorGUI.FloatField(minRect, (float)System.Math.Round(min, 3));
        EditorGUI.MinMaxSlider(sliderRect, ref min, ref max, _limitMin, _limitMax);
        max = EditorGUI.FloatField(maxRect, (float)System.Math.Round(max, 3));

        EditorGUI.indentLevel = indent;
        if (EditorGUI.EndChangeCheck())
        {
            min = Mathf.Clamp(min, _limitMin, _limitMax);
            max = Mathf.Clamp(max, _limitMin, _limitMax);
            if (min > max) min = max;
            prop.vectorValue = new Vector4(min, max, v.z, v.w);
        }
        EditorGUI.showMixedValue = false;
    }
}
