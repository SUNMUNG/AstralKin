using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using AstralKin.Player;
using UnityEditor;
using UnityEngine;

namespace AstralKin.EditorTools
{
    // TEMP: 테스트용 도구. 최종 아트와 스프라이트 가져오기 설정은 SH 담당이라, 이 도구는 테스트 그림을 넣을 때만 쓴다.
    /// <summary>
    /// PixelLab 캐릭터(형태 하나)를 통째로 가져온다: ZIP을 받아 풀고, 동작 폴더를 PlayerAction에 맞춰
    /// Art 폴더로 복사한 뒤, 스프라이트 설정(Point, 무압축, PPU 32)과 CharacterAnimSet을 채운다.
    /// 메뉴: AstralKin > TEMP > PixelLab 테스트 캐릭터 가져오기
    /// 2차 형태도 같은 동작 이름(idle, run, dash, attack, heavy, skill_q, skill_e, ult, hurt, down)으로 만들면 그대로 쓸 수 있다.
    /// </summary>
    public class PixelLabCharacterImporter : EditorWindow
    {
        static readonly string[] Dirs = { "south", "south-east", "east", "north-east", "north" };

        // 동작 폴더 이름(PixelLab에서 붙인 이름) → PlayerAction. 앞에서부터 맞는 것을 쓴다.
        static readonly (string key, PlayerAction action, bool loop)[] NameMap =
        {
            ("skill_q", PlayerAction.SkillQ, false),
            ("skill_e", PlayerAction.SkillE, false),
            ("idle", PlayerAction.Idle, true),
            ("run", PlayerAction.Run, true),
            ("dash", PlayerAction.Dash, false),
            ("heavy", PlayerAction.Heavy, false),
            ("attack", PlayerAction.Attack, false),
            ("ult", PlayerAction.Ult, false),
            ("hurt", PlayerAction.Hurt, false),
            ("taking-punch", PlayerAction.Hurt, false),
            ("down", PlayerAction.Down, false),
            ("death", PlayerAction.Down, false),
        };

        string characterId = "";
        string artFolder = "Assets/_Test/NK/Art/";
        CharacterAnimSet animSet;

        [MenuItem("AstralKin/TEMP/PixelLab 테스트 캐릭터 가져오기")]
        static void Open() => GetWindow<PixelLabCharacterImporter>("PixelLab 가져오기");

        void OnGUI()
        {
            EditorGUILayout.HelpBox("PixelLab 캐릭터 ID(형태 하나)를 넣고 가져오기를 누르면, 동작 그림을 Art 폴더에 복사하고 AnimSet을 채웁니다.", MessageType.Info);
            characterId = EditorGUILayout.TextField("캐릭터 ID", characterId);
            artFolder = EditorGUILayout.TextField("Art 폴더", artFolder);
            animSet = (CharacterAnimSet)EditorGUILayout.ObjectField("AnimSet", animSet, typeof(CharacterAnimSet), false);
            using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(characterId) || animSet == null))
            {
                if (GUILayout.Button("가져오기")) UnityEngine.Debug.Log(Import(characterId, artFolder, animSet));
            }
        }

        /// <summary>가져오기를 실행하고 결과 요약을 돌려준다.</summary>
        public static string Import(string characterId, string artFolder, CharacterAnimSet set)
        {
            artFolder = artFolder.TrimEnd('/');
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string tempDir = Path.Combine(projectRoot, "Temp", "pixellab_" + characterId);
            string zip = tempDir + ".zip";
            // ?states= 로 이 형태 하나만 받는다 (같은 그룹의 다른 형태는 빼고)
            using (var wc = new System.Net.WebClient())
                wc.DownloadFile($"https://api.pixellab.ai/mcp/characters/{characterId}/download?states={characterId}", zip);
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            Directory.CreateDirectory(tempDir);
            RunTar(zip, tempDir);

            string stateDir = FindStateDir(tempDir);
            var log = new System.Text.StringBuilder();
            log.AppendLine("state folder: " + Path.GetFileName(stateDir));

            string animRoot = Path.Combine(stateDir, "animations");
            var clips = new List<CharacterAnimSet.Clip>();
            if (Directory.Exists(animRoot))
            {
                foreach (var animDir in Directory.GetDirectories(animRoot))
                {
                    string name = Path.GetFileName(animDir).ToLowerInvariant();
                    var match = NameMap.FirstOrDefault(m => name.Contains(m.key));
                    if (match.key == null) { log.AppendLine("skip (이름 규칙 없음): " + name); continue; }
                    if (clips.Any(c => c.action == match.action)) { log.AppendLine("skip (이미 있음): " + name); continue; }
                    string actionName = match.action.ToString();
                    var clip = new CharacterAnimSet.Clip { action = match.action, loop = match.loop, fps = match.loop ? 8f : 12f };
                    for (int d = 0; d < Dirs.Length; d++)
                    {
                        string src = Path.Combine(animDir, Dirs[d]);
                        Sprite[] sprites = Array.Empty<Sprite>();
                        if (Directory.Exists(src))
                        {
                            var frames = Directory.GetFiles(src, "frame_*.png").OrderBy(f => f).ToArray();
                            sprites = new Sprite[frames.Length];
                            for (int i = 0; i < frames.Length; i++)
                                sprites[i] = CopySprite(frames[i], $"{artFolder}/{actionName}/{Dirs[d]}_{i:00}.png", projectRoot);
                        }
                        switch (d)
                        {
                            case 0: clip.s = sprites; break;
                            case 1: clip.se = sprites; break;
                            case 2: clip.e = sprites; break;
                            case 3: clip.ne = sprites; break;
                            default: clip.n = sprites; break;
                        }
                    }
                    clips.Add(clip);
                    log.AppendLine($"{actionName}: {clip.s.Length}/{clip.se.Length}/{clip.e.Length}/{clip.ne.Length}/{clip.n.Length} frames (from '{name}')");
                }
            }

            string rotDir = Path.Combine(stateDir, "rotations");
            if (Directory.Exists(rotDir))
            {
                var rot = new Sprite[5];
                for (int d = 0; d < Dirs.Length; d++)
                {
                    string f = Path.Combine(rotDir, Dirs[d] + ".png");
                    if (File.Exists(f)) rot[d] = CopySprite(f, $"{artFolder}/rotations/{Dirs[d]}.png", projectRoot);
                }
                set.rotations = rot;
            }

            set.clips = clips;
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        static string FindStateDir(string root)
        {
            var candidates = Directory.GetDirectories(root)
                .Where(d => Directory.Exists(Path.Combine(d, "rotations")) || Directory.Exists(Path.Combine(d, "animations")))
                .ToList();
            if (candidates.Count == 1) return candidates[0];
            throw new Exception("형태 폴더가 1개가 아닙니다: " + string.Join(", ", candidates.Select(Path.GetFileName)));
        }

        static Sprite CopySprite(string srcFile, string assetPath, string projectRoot)
        {
            string full = Path.Combine(projectRoot, assetPath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            File.Copy(srcFile, full, true);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            var ti = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = 32;
            ti.filterMode = FilterMode.Point;
            ti.mipmapEnabled = false;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.alphaIsTransparency = true;
            var s = new TextureImporterSettings();
            ti.ReadTextureSettings(s);
            s.spriteAlignment = (int)SpriteAlignment.Center;
            s.spriteMeshType = SpriteMeshType.FullRect;
            ti.SetTextureSettings(s);
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        static void RunTar(string zip, string outDir)
        {
            var psi = new ProcessStartInfo("tar", $"-xf \"{zip}\" -C \"{outDir}\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true
            };
            using (var p = Process.Start(psi))
            {
                string err = p.StandardError.ReadToEnd();
                p.WaitForExit(120000);
                if (p.ExitCode != 0) throw new Exception("압축 풀기 실패: " + err);
            }
        }
    }
}
