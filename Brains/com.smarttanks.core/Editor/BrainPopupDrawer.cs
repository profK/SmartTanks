using System.Linq;
using SmartTanks;
using Unity.Behavior;
using UnityEditor;
using UnityEngine;

[CustomPropertyDrawer(typeof(BrainPopupAttribute))]
public class BrainPopupDrawer : PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        string[] names = BrainLibrary.LoadAll().Select(b => b.name).ToArray();
        if (names.Length == 0) { EditorGUI.PropertyField(position, property, label); return; }
        int index = System.Array.IndexOf(names, property.stringValue);
        var options = index < 0 ? names.Prepend(property.stringValue + " (missing)").ToArray() : names;
        int shown = index < 0 ? 0 : index;
        EditorGUI.BeginProperty(position, label, property);
        EditorGUI.BeginChangeCheck();
        int picked = EditorGUI.Popup(position, label.text, shown, options);
        if (EditorGUI.EndChangeCheck() && !(index < 0 && picked == 0))
            property.stringValue = names[index < 0 ? picked - 1 : picked];
        EditorGUI.EndProperty();
    }
}
