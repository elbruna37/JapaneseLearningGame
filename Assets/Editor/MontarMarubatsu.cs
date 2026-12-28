using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// TEMPORAL: crea en Game.unity los objetos del jefe Marubatsu y enlaza sus referencias. Se borra una vez montado.
public static class MontarMarubatsu
{
    const float W = 724f, H = 1024f;   // cada página se monta en píxeles de esta medida
    const string Sprites = "Assets/Sprites/UI/Marubatsu/";
    static readonly Color Ink = new Color(0.11f, 0.153f, 0.2f);

    [MenuItem("Tools/Montar Marubatsu")]
    public static void Montar()
    {
        var hud = Object.FindObjectOfType<HUDManager>(true);
        Transform tutorial = hud.canvasTutorial.transform;
        Transform left = tutorial.Find("LeftPageCanvas"), right = tutorial.Find("RightPageCanvas");

        foreach (Transform old in new[] { tutorial.Find("Boss"), left.Find("Marubatsu"), right.Find("Marubatsu") })
            if (old != null) Object.DestroyImmediate(old.gameObject);

        // Esquinas de cada hoja en coordenadas del Canvas (las mismas que PageGridLayout en AnswerRows y PairRows)
        RectTransform leftRoot = PageRoot(left, new Vector3(19.1863f, 0.9632f, 0.022f), new Vector3(20.5585f, 0.9632f, 0.0346f), new Vector3(19.1863f, -0.9526f, 0.022f));
        RectTransform rightRoot = PageRoot(right, new Vector3(19.1545f, 0.9632f, 0.0186f), new Vector3(20.5239f, 0.9632f, 0.0186f), new Vector3(19.1545f, -0.9526f, 0.0186f));

        var boards = new[] { Board(leftRoot), Board(rightRoot) };
        var buttons = new Button[9];
        for (int i = 0; i < 9; i++)
        {
            bool onLeft = i < 5;
            int count = onLeft ? 5 : 4, n = onLeft ? i : i - 5;
            buttons[i] = CallButton(onLeft ? leftRoot : rightRoot, "Romaji " + (i + 1), 362f + (n - (count - 1) / 2f) * 124f, 800f);
        }
        TextMeshProUGUI round = Text(leftRoot, "Ronda", 362f, 905f, 600f, 70f, 46f, "IndieFlower");
        TextMeshProUGUI message = Text(rightRoot, "Mensaje", 362f, 905f, 640f, 70f, 46f, "IndieFlower");

        var boss = new GameObject("Boss") { layer = tutorial.gameObject.layer };
        boss.transform.SetParent(tutorial, false);
        var page = boss.AddComponent<MarubatsuPage>();
        var level = boss.AddComponent<BossLevel>();

        var so = new SerializedObject(page);
        SetArray(so, "pageRoots", leftRoot.gameObject, rightRoot.gameObject);
        SetArray(so, "boards", boards);
        SetArray(so, "callButtons", buttons);
        so.FindProperty("roundText").objectReferenceValue = round;
        so.FindProperty("messageText").objectReferenceValue = message;
        so.FindProperty("timerText").objectReferenceValue = right.Find("TimerText").GetComponent<TextMeshProUGUI>();
        so.FindProperty("hourglass").objectReferenceValue = Object.FindObjectOfType<RelojDeArena>(true);
        so.ApplyModifiedPropertiesWithoutUndo();

        so = new SerializedObject(level);
        so.FindProperty("marubatsuPage").objectReferenceValue = page;
        so.ApplyModifiedPropertiesWithoutUndo();

        so = new SerializedObject(hud);
        so.FindProperty("bossMode").objectReferenceValue = boss;
        so.ApplyModifiedPropertiesWithoutUndo();

        boss.SetActive(false);
        leftRoot.gameObject.SetActive(false);
        rightRoot.gameObject.SetActive(false);
        EditorSceneManager.MarkSceneDirty(hud.gameObject.scene);
        Debug.Log("Marubatsu montado en " + hud.gameObject.scene.name);
    }

    static RectTransform PageRoot(Transform canvas, Vector3 topLeft, Vector3 topRight, Vector3 bottomLeft)
    {
        RectTransform rt = Rect(canvas, "Marubatsu", W, H);
        rt.localPosition = (topRight + bottomLeft) / 2f + Vector3.back * 0.015f;
        rt.localRotation = Quaternion.LookRotation(Vector3.Cross(topRight - topLeft, topLeft - bottomLeft), topLeft - bottomLeft);
        rt.localScale = Vector3.one * Mathf.Min((topRight - topLeft).magnitude / W, (topLeft - bottomLeft).magnitude / H);
        return rt;
    }

    static RectTransform Rect(Transform parent, string name, float w, float h)
    {
        var go = new GameObject(name, typeof(RectTransform)) { layer = parent.gameObject.layer };
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    // x e y en píxeles de la página, desde la esquina de arriba a la izquierda
    static RectTransform At(RectTransform page, string name, float x, float y, float w, float h)
    {
        RectTransform rt = Rect(page, name, w, h);
        rt.anchoredPosition = new Vector2(x - W / 2f, H / 2f - y);
        return rt;
    }

    static MarubatsuBoard Board(RectTransform page)
    {
        const float Size = 540f, Cell = Size / 3f;
        RectTransform root = At(page, "Tablero", 362f, 440f, Size, Size);
        var board = root.gameObject.AddComponent<MarubatsuBoard>();

        Image grid = AddImage(Rect(root, "Lineas", Size, Size), "Tablero");
        grid.color = Ink;
        grid.type = Image.Type.Filled;
        grid.fillMethod = Image.FillMethod.Horizontal;

        var kana = new TextMeshProUGUI[9];
        var marks = new Image[9];
        for (int i = 0; i < 9; i++)
        {
            var pos = new Vector2((i % 3 - 1) * Cell, (1 - i / 3) * Cell);
            RectTransform cell = Rect(root, "Casilla " + (i + 1), Cell, Cell);
            cell.anchoredPosition = pos;
            kana[i] = AddText(Rect(cell, "Kana", Cell, Cell), 104f, "KleeOne");
            marks[i] = AddImage(Rect(cell, "Marca", Cell * 0.92f, Cell * 0.92f), "Maru");
        }

        var so = new SerializedObject(board);
        so.FindProperty("grid").objectReferenceValue = grid;
        SetArray(so, "kanaTexts", kana);
        SetArray(so, "marks", marks);
        so.FindProperty("maruSprite").objectReferenceValue = Load("Maru");
        so.FindProperty("batsuSprite").objectReferenceValue = Load("Batsu");
        so.ApplyModifiedPropertiesWithoutUndo();
        return board;
    }

    static Button CallButton(RectTransform page, string name, float x, float y)
    {
        RectTransform rt = At(page, name, x, y, 118f, 100f);
        var area = rt.gameObject.AddComponent<Image>();   // solo recibe el clic
        area.color = Color.clear;
        TextMeshProUGUI label = AddText(Rect(rt, "Texto", 118f, 100f), 64f, "IndieFlower");
        label.text = "ka";
        var button = rt.gameObject.AddComponent<Button>();
        button.targetGraphic = label;
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(1f, 1f, 1f, 0.65f);
        colors.pressedColor = new Color(1f, 1f, 1f, 0.45f);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(1f, 1f, 1f, 0.55f);
        button.colors = colors;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        return button;
    }

    static TextMeshProUGUI Text(RectTransform page, string name, float x, float y, float w, float h, float size, string font) =>
        AddText(At(page, name, x, y, w, h), size, font);

    static TextMeshProUGUI AddText(RectTransform rt, float size, string font)
    {
        var text = rt.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Fonts/" + font + "-Regular SDF.asset");
        text.fontSize = size;
        text.color = Ink;
        text.alignment = TextAlignmentOptions.Center;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        return text;
    }

    static Image AddImage(RectTransform rt, string sprite)
    {
        var image = rt.gameObject.AddComponent<Image>();
        image.sprite = Load(sprite);
        image.raycastTarget = false;
        return image;
    }

    static Sprite Load(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(Sprites + name + ".png");

    static void SetArray(SerializedObject so, string property, params Object[] values)
    {
        SerializedProperty p = so.FindProperty(property);
        p.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }
}
