using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;

/// Turns the sprite sheets in Assets/Sprites/Characters into sliced sprites, animation clips and an Animator Controller
/// per character. To add a character: put its folder there, add an entry to the table, run Game > Build Characters.
/// Existing files are updated in place, so prefabs keep their links.
public static class CharacterBuilder
{
    private const string Source = "Assets/Sprites/Characters/", Target = "Assets/Animations/Characters/";

    private const float StartsRunning = 0.9f;      // Speed from which on it runs

    private class Clip
    {
        public string name, sheet; public int from, to; public float fps; public bool loop;
        // States that follow from the movement. Everything else is an action with a trigger.
        public bool IsMotion => name == "idle" || name == "run" || name == "jump" || name == "fall";
    }

    private class Character
    {
        public string folder; public int cell; public float pixelsPerUnit; public Vector2 pivot;    // Pivot in pixels from the top left of a cell
        public List<Clip> clips = new List<Clip>();
        public Character Add(string name, string sheet, int from, int to, float fps, bool loop = false) { clips.Add(new Clip { name = name, sheet = sheet, from = from, to = to, fps = fps, loop = loop }); return this; }
    }

    private static Character New(string folder, int cell, float ppu, float x, float feet) { return new Character { folder = folder, cell = cell, pixelsPerUnit = ppu, pivot = new Vector2(x, feet) }; }

    // The pictures from..to of a sheet; backwards when "from" is the larger one.
    // Attacks come in two parts: "_windup" is stretched to the length of the warning, the strike starts on the frame that hits
    private static readonly Character[] characters =
    {
        New("Martial Hero 2", 200, 32, 97, 128)
            .Add("idle", "Idle", 0, 3, 8, true).Add("run", "Run", 0, 7, 14, true).Add("jump", "Jump", 0, 1, 10, true).Add("fall", "Fall", 0, 1, 10, true)
            .Add("attack1_windup", "Attack1", 0, 1, 8).Add("attack1", "Attack1", 2, 3, 10).Add("attack2_windup", "Attack2", 0, 1, 8).Add("attack2", "Attack2", 2, 3, 10)
            .Add("hurt", "Take hit", 0, 2, 12).Add("death", "Death", 0, 6, 10),
        New("Martial Hero 3", 126, 24, 66, 82)
            .Add("idle", "Idle", 0, 9, 10, true).Add("run", "Run", 0, 7, 12, true).Add("jump", "Going Up", 0, 2, 10, true).Add("fall", "Going Down", 0, 2, 10, true)
            .Add("attack1_windup", "Attack1", 0, 3, 8).Add("attack1", "Attack1", 4, 6, 14).Add("attack2_windup", "Attack2", 0, 2, 8).Add("attack2", "Attack2", 3, 5, 14)
            .Add("attack3_windup", "Attack3", 0, 5, 10).Add("attack3", "Attack3", 6, 8, 14).Add("hurt", "Take Hit", 0, 2, 12).Add("death", "Death", 0, 10, 12),
        New("Huntress", 150, 24, 76, 97)
            .Add("idle", "Idle", 0, 7, 10, true).Add("run", "Run", 0, 7, 14, true).Add("jump", "Jump", 0, 1, 10, true).Add("fall", "Fall", 0, 1, 10, true)
            .Add("attack1_windup", "Attack1", 0, 2, 9).Add("attack1", "Attack1", 3, 4, 10).Add("attack2_windup", "Attack2", 0, 2, 9).Add("attack2", "Attack2", 3, 4, 10)
            .Add("throw_windup", "Attack3", 0, 5, 10).Add("throw", "Attack3", 6, 6, 6).Add("hurt", "Take hit", 0, 2, 12).Add("death", "Death", 0, 7, 11),
        // She never walks: idle is the pose with the cloak billowing, run the one with the knee up
        New("Evil Wizard 3", 140, 32, 72, 97)
            .Add("idle", "Fall", 0, 2, 8, true).Add("run", "Jump", 0, 2, 8, true).Add("stand", "Idle", 0, 9, 10, true).Add("walk", "Walk", 0, 7, 10, true)
            .Add("cast_windup", "Attack", 0, 7, 12).Add("cast", "Attack", 8, 12, 14).Add("hurt", "Get hit", 0, 2, 12).Add("death", "Death", 0, 17, 16),
        New("Bat", 87, 32, 46, 52)
            .Add("idle", "fly", 0, 10, 16, true).Add("run", "fly", 0, 10, 20, true)
            .Add("claw_windup", "attack", 0, 4, 12).Add("dive", "attack", 5, 7, 12).Add("claw", "attack", 8, 10, 14).Add("hurt", "hurt", 0, 2, 12)
            .Add("tumble", "fly-to-fall", 0, 2, 14).Add("plunge", "fall", 0, 4, 14, true).Add("death", "death", 0, 3, 12),
        New("Mimic", 146, 24, 74, 83)
            .Add("idle", "idle_transformed", 0, 8, 10, true).Add("run", "walk", 0, 5, 12, true)
            .Add("closed", "Idle_closed", 0, 0, 1, true).Add("opening", "opening", 0, 5, 12).Add("transform", "transform", 0, 6, 12)
            .Add("fold", "transform", 6, 0, 12).Add("closing", "opening", 5, 0, 12)
            .Add("bite_windup", "attack_1", 0, 12, 16).Add("bite", "attack_1", 13, 13, 6).Add("tongue_windup", "attack_2", 0, 8, 14).Add("tongue", "attack_2", 9, 12, 14)
            .Add("hurt", "hurt", 0, 2, 12).Add("death", "death", 0, 5, 12),
        New("Rat", 70, 24, 34, 45)
            .Add("idle", "idle", 0, 9, 10, true).Add("run", "run", 0, 7, 16, true)
            .Add("bite_windup", "attack_bite", 0, 6, 12).Add("bite", "attack_bite", 7, 11, 14).Add("hurt", "hurt", 0, 2, 12).Add("death", "rat-death", 0, 5, 12),
        New("Slime", 156, 24, 74, 87)
            .Add("idle", "idle", 0, 13, 10, true).Add("run", "walk", 0, 5, 10, true)
            .Add("lunge_windup", "attack", 0, 8, 12).Add("lunge", "attack", 9, 18, 14).Add("hurt", "hurt", 0, 2, 12).Add("death", "death", 0, 10, 12).Add("rise", "death", 10, 0, 14),
    };

    // Things that are thrown: sheet, width and height of a cell, pixels per unit
    private static readonly (string sheet, int width, int height, float ppu)[] projectiles =
    {
        ("Huntress/Spear move", 60, 20, 24), ("Huntress/Spear", 60, 20, 24), ("Evil Wizard 3/Projectile/Moving", 50, 50, 32), ("Evil Wizard 3/Projectile/Explode", 50, 50, 32),
        ("Goblin/Bomb_sprite", 100, 100, 24),
    };

    [MenuItem("Game/Build Characters")]
    public static void Build()
    {
        foreach (var p in projectiles)
            Slice(Source + p.sheet + ".png", p.width, p.height, p.ppu, new Vector2(0.5f, 0.5f));
        foreach (Character c in characters)
        {
            // Every sheet of the folder, also those that no clip uses yet
            foreach (string sheet in c.clips.Select(clip => clip.sheet).Distinct())
                Slice(Source + c.folder + "/" + sheet + ".png", c.cell, c.cell, c.pixelsPerUnit, new Vector2(c.pivot.x / c.cell, 1f - c.pivot.y / c.cell));
            Directory.CreateDirectory(Target + c.folder);
            AssetDatabase.Refresh();
            Dictionary<string, AnimationClip> clips = c.clips.ToDictionary(clip => clip.name, clip => MakeClip(c, clip));
            if (clips.ContainsKey("idle"))
                MakeController(c, clips);
        }
        AssetDatabase.SaveAssets();
    }

    private static void Slice(string path, int width, int height, float ppu, Vector2 pivot)
    {
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = ppu;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.maxTextureSize = 4096;
        TextureImporterSettings settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;      // Room for the outline of elites
        settings.spriteGenerateFallbackPhysicsOutline = false;
        importer.SetTextureSettings(settings);

        SpriteDataProviderFactories factories = new SpriteDataProviderFactories();
        factories.Init();
        ISpriteEditorDataProvider provider = factories.GetSpriteEditorDataProviderFromObject(importer);
        provider.InitSpriteEditorDataProvider();
        Dictionary<string, GUID> old = provider.GetSpriteRects().ToDictionary(r => r.name, r => r.spriteID);
        importer.GetSourceTextureWidthAndHeight(out int textureWidth, out int textureHeight);
        List<SpriteRect> rects = new List<SpriteRect>();
        for (int i = 0; i < textureWidth / width; i++)
        {
            string name = Path.GetFileNameWithoutExtension(path) + "_" + i;
            rects.Add(new SpriteRect
            {
                name = name, rect = new Rect(i * width, textureHeight - height, width, height), alignment = SpriteAlignment.Custom, pivot = pivot,
                spriteID = old.TryGetValue(name, out GUID id) ? id : GUID.Generate()
            });
        }
        provider.SetSpriteRects(rects.ToArray());
        provider.GetDataProvider<ISpriteNameFileIdDataProvider>()?.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
        provider.Apply();
        importer.SaveAndReimport();
    }

    private static AnimationClip MakeClip(Character c, Clip info)
    {
        Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(Source + c.folder + "/" + info.sheet + ".png").OfType<Sprite>().OrderBy(s => int.Parse(s.name.Substring(s.name.LastIndexOf('_') + 1))).ToArray();
        string path = Target + c.folder + "/" + c.folder + "@" + info.name + ".anim";
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        bool isNew = clip == null;
        if (isNew)
            clip = new AnimationClip();
        clip.ClearCurves();
        foreach (EditorCurveBinding old in AnimationUtility.GetObjectReferenceCurveBindings(clip))
            AnimationUtility.SetObjectReferenceCurve(clip, old, null);
        clip.frameRate = 60f;
        int count = Mathf.Abs(info.to - info.from) + 1, direction = info.to < info.from ? -1 : 1;
        ObjectReferenceKeyframe[] keys = new ObjectReferenceKeyframe[count + 1];
        for (int i = 0; i <= count; i++)        // The last picture twice, so it is shown as long as the others
            keys[i] = new ObjectReferenceKeyframe { time = (i < count ? i : count - 1f / 60f * info.fps) / info.fps, value = sprites[info.from + direction * Mathf.Min(i, count - 1)] };
        AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), keys);
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = info.loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        if (isNew)
            AssetDatabase.CreateAsset(clip, path);
        EditorUtility.SetDirty(clip);
        return clip;
    }

    // Idle, run and a jump/fall blend tree like the Samurai's, and one state per action
    private static void MakeController(Character c, Dictionary<string, AnimationClip> clips)
    {
        string path = Target + c.folder + "/" + c.folder + ".controller";
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (controller == null)
            controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        // Start from an empty layer, in the same file
        while (controller.parameters.Length > 0)
            controller.RemoveParameter(0);
        while (controller.layers.Length > 0)
            controller.RemoveLayer(0);
        foreach (Object part in AssetDatabase.LoadAllAssetsAtPath(path))
            if (part != controller && part != null)
                Object.DestroyImmediate(part, true);
        controller.AddLayer("Base Layer");
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("yVelocity", AnimatorControllerParameterType.Float);
        controller.AddParameter(new AnimatorControllerParameter { name = "isGrounded", type = AnimatorControllerParameterType.Bool, defaultBool = true });
        controller.AddParameter("isActing", AnimatorControllerParameterType.Bool);
        controller.AddParameter(new AnimatorControllerParameter { name = "actionSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
        controller.AddParameter(new AnimatorControllerParameter { name = "runSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });

        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState idle = machine.AddState("Idle", new Vector3(300, 0)), run = machine.AddState("Run", new Vector3(300, 80));
        idle.motion = clips["idle"];
        run.motion = clips["run"];
        run.speedParameterActive = true;
        run.speedParameter = "runSpeed";
        machine.defaultState = idle;
        // Two limits, so it does not flicker between them
        Link(idle, run).AddCondition(AnimatorConditionMode.Greater, StartsRunning, "Speed");
        Link(run, idle).AddCondition(AnimatorConditionMode.Less, 0.4f, "Speed");
        AnimatorState air = null;
        if (clips.ContainsKey("jump"))
        {
            air = controller.CreateBlendTreeInController("Jump/Fall Blend Tree", out BlendTree tree);
            tree.blendParameter = "yVelocity";
            tree.useAutomaticThresholds = false;
            // Two pictures cannot be mixed, so they change over at the top of the jump
            tree.AddChild(clips["fall"], -0.01f);
            tree.AddChild(clips["jump"], 0.01f);
            foreach (AnimatorState state in new[] { idle, run })
                Link(state, air).AddCondition(AnimatorConditionMode.IfNot, 0f, "isGrounded");
            Leave(air, AnimatorConditionMode.If, "isGrounded", idle, run, null);
        }

        int row = 0;
        foreach (Clip info in c.clips.Where(clip => !clip.IsMotion))
        {
            controller.AddParameter(info.name, AnimatorControllerParameterType.Trigger);
            AnimatorState state = machine.AddState(info.name, new Vector3(620, 60 * row++));
            state.motion = clips[info.name];
            state.speedParameterActive = true;
            state.speedParameter = "actionSpeed";
            AnimatorStateTransition start = machine.AddAnyStateTransition(state);
            start.duration = 0f;
            start.hasExitTime = false;
            start.canTransitionToSelf = true;
            start.AddCondition(AnimatorConditionMode.If, 0f, info.name);
            Leave(state, AnimatorConditionMode.IfNot, "isActing", idle, run, air);
        }
        EditorUtility.SetDirty(controller);
    }

    // Straight to what the body is doing, without a picture of standing in between
    private static void Leave(AnimatorState from, AnimatorConditionMode mode, string parameter, AnimatorState idle, AnimatorState run, AnimatorState air)
    {
        if (air != null)
        {
            AnimatorStateTransition fall = Link(from, air);
            fall.AddCondition(mode, 0f, parameter);
            fall.AddCondition(AnimatorConditionMode.IfNot, 0f, "isGrounded");
        }
        AnimatorStateTransition go = Link(from, run);
        go.AddCondition(mode, 0f, parameter);
        go.AddCondition(AnimatorConditionMode.Greater, StartsRunning, "Speed");
        Link(from, idle).AddCondition(mode, 0f, parameter);
    }

    private static AnimatorStateTransition Link(AnimatorState from, AnimatorState to)
    {
        AnimatorStateTransition link = from.AddTransition(to);
        link.hasExitTime = false;
        link.duration = 0f;
        return link;
    }
}
