using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// LevelDatabase 关卡条目的自定义 Inspector：
/// 把 sceneName 画成可拖入 .unity 的场景资产框，并在底部提示该关实际会走哪种进入方式：
///   地图 JSON（优先） → 指定场景 → 默认场景。
/// </summary>
[CustomPropertyDrawer(typeof(LevelDatabase.LevelEntry))]
public class LevelEntryDrawer : PropertyDrawer
{
    private const float Spacing = 2f;
    private const float LineHeight = 18f;
    private const float StatusHeight = 22f;

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        float height = 0f;
        SerializedProperty iter = property.Copy();
        SerializedProperty end = property.GetEndProperty();
        bool enterChildren = true;

        while (iter.NextVisible(enterChildren) && !SerializedProperty.EqualContents(iter, end))
        {
            enterChildren = false;
            if (iter.name == "sceneName")
            {
                height += (LineHeight + Spacing) * 2; // 小标题 + 拖入框
                continue;
            }
            if (iter.name == "cameraPosition")
                height += LineHeight + Spacing; // “摄像头”小标题
            height += EditorGUI.GetPropertyHeight(iter, new GUIContent(iter.displayName), true) + Spacing;
        }

        return height + StatusHeight;
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);

        float y = position.y;
        float width = position.width;
        SerializedProperty iter = property.Copy();
        SerializedProperty end = property.GetEndProperty();
        bool enterChildren = true;

        while (iter.NextVisible(enterChildren) && !SerializedProperty.EqualContents(iter, end))
        {
            enterChildren = false;

            if (iter.name == "sceneName")
            {
                EditorGUI.LabelField(new Rect(position.x, y, width, LineHeight),
                    "场景（没有地图 JSON 时使用，可直接拖入 .unity 场景）", EditorStyles.boldLabel);
                y += LineHeight + Spacing;
                DrawSceneField(new Rect(position.x, y, width, LineHeight), iter);
                y += LineHeight + Spacing;
                continue;
            }

            if (iter.name == "cameraPosition")
            {
                EditorGUI.LabelField(new Rect(position.x, y, width, LineHeight), "摄像头", EditorStyles.boldLabel);
                y += LineHeight + Spacing;
            }

            float height = EditorGUI.GetPropertyHeight(iter, new GUIContent(iter.displayName), true);
            EditorGUI.PropertyField(new Rect(position.x, y, width, height), iter,
                new GUIContent(iter.displayName), true);
            y += height + Spacing;
        }

        DrawStatus(new Rect(position.x, y, width, StatusHeight), property);

        EditorGUI.EndProperty();
    }

    private static void DrawSceneField(Rect rect, SerializedProperty sceneNameProperty)
    {
        string currentName = sceneNameProperty.stringValue;
        SceneAsset current = FindSceneAsset(currentName);

        EditorGUI.BeginChangeCheck();
        SceneAsset picked = (SceneAsset)EditorGUI.ObjectField(
            rect, GUIContent.none, current, typeof(SceneAsset), false);
        if (EditorGUI.EndChangeCheck())
            sceneNameProperty.stringValue = picked != null ? picked.name : "";
    }

    private static void DrawStatus(Rect rect, SerializedProperty property)
    {
        SerializedProperty mapAsset = property.FindPropertyRelative("mapJsonAsset");
        SerializedProperty streamingPath = property.FindPropertyRelative("streamingAssetsMapPath");
        SerializedProperty sceneName = property.FindPropertyRelative("sceneName");

        bool hasMap = mapAsset.objectReferenceValue != null ||
                      !string.IsNullOrWhiteSpace(streamingPath.stringValue);
        string scene = sceneName.stringValue != null ? sceneName.stringValue.Trim() : "";

        string message;
        Color color;
        if (hasMap)
        {
            message = "进入方式：① 读取地图 JSON（优先）→ 进入游戏场景按 JSON 生成地图";
            color = new Color(0.45f, 0.85f, 0.5f);
        }
        else if (!string.IsNullOrEmpty(scene))
        {
            if (IsSceneInBuildSettings(scene))
            {
                message = $"进入方式：② 未配置 JSON → 进入指定场景 \"{scene}\"";
                color = new Color(0.55f, 0.8f, 1f);
            }
            else
            {
                message = $"注意：场景 \"{scene}\" 不在 Build Settings 中，运行时会退回默认场景";
                color = new Color(1f, 0.85f, 0.35f);
            }
        }
        else
        {
            message = "进入方式：③ 未配置 JSON 与场景 → 进入默认场景（Game Scene Name）";
            color = new Color(0.85f, 0.8f, 0.55f);
        }

        Color previous = EditorStyles.label.normal.textColor;
        EditorStyles.label.normal.textColor = color;
        EditorGUI.LabelField(rect, message, EditorStyles.boldLabel);
        EditorStyles.label.normal.textColor = previous;
    }

    private static SceneAsset FindSceneAsset(string sceneName)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
            return null;

        string trimmed = sceneName.Trim();
        foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
        {
            if (string.Equals(Path.GetFileNameWithoutExtension(scene.path), trimmed,
                    StringComparison.OrdinalIgnoreCase))
                return AssetDatabase.LoadAssetAtPath<SceneAsset>(scene.path);
        }

        foreach (string guid in AssetDatabase.FindAssets(trimmed + " t:Scene"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.Equals(Path.GetFileNameWithoutExtension(path), trimmed,
                    StringComparison.OrdinalIgnoreCase))
                return AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
        }

        return null;
    }

    private static bool IsSceneInBuildSettings(string sceneName)
    {
        foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
        {
            if (scene.enabled && string.Equals(Path.GetFileNameWithoutExtension(scene.path), sceneName,
                    StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}