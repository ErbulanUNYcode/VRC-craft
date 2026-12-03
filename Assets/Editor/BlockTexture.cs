using System;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace VRC_MINE.Tools
{
	[CreateAssetMenu(fileName = "BlockTexture", menuName = "MineTools/Blocks/BlockTexture")]
	public class BlockTexture : ScriptableObject
	{
		[SerializeField]
		public Color leafTint = Color.white;

		[HideInInspector]
		[SerializeField]
		private SideData[] sides = new SideData[6];

		[HideInInspector]
		[SerializeField]
		private SideData[] leaves = new SideData[6];

		[HideInInspector, SerializeField]
		private SideData[] snow = new SideData[6];

		public SideData GetSnow(BlockSide side) => snow[(int)side];
		public void SetSnow(BlockSide side, SideData value) => snow[(int)side] = value;

		public void SetSide(BlockSide side, SideData value)
		{
			sides[(int)side] = value;
		}
		public void SetLeave(BlockSide side, SideData value)
		{
			leaves[(int)side] = value;
		}

		public SideData GetSide(BlockSide side)
		{
			return sides[(int)side];
		}
		public SideData GetLeave(BlockSide side)
		{
			return leaves[(int)side];
		}

		public Color GetPreviewColor()
		{
			Color sum = Color.black;
			int count = 0;
			var previewBiomeLeafColor = new Color(0.45f, 1f, 0.45f, 1f);
			for (int i = 0; i < sides.Length; i++)
			{
				var texture = sides[i].texture;
				if (texture == null || !texture.isReadable) continue;

				int lastMip = Mathf.Max(0, texture.mipmapCount - 1);
				Color color = texture.GetPixel(0, 0, lastMip);
				var maskTexture = leaves[i].texture;
				if (maskTexture != null && maskTexture.isReadable)
				{
					int maskMip = Mathf.Max(0, maskTexture.mipmapCount - 1);
					Color mask = maskTexture.GetPixel(0, 0, maskMip);
					if (mask.a > 0.5f)
					{
						float strength = mask.g * leafTint.g;
						color = previewBiomeLeafColor * strength;
						color.r += leafTint.r * mask.g;
						color.b += leafTint.b * mask.g;
						color.r = Mathf.Clamp01(color.r);
						color.g = Mathf.Clamp01(color.g);
						color.b = Mathf.Clamp01(color.b);
						color.a = Mathf.Clamp01(color.a);
					}
				}

				sum += color;
				count++;
			}

			if (count == 0) return Color.black;
			var average = sum / count;
			average.a = 1f;
			return average;
		}

		internal Color32[] GetSideData(BlockSide side)
		{
			return GetData(sides[(int)side], side);
		}
		internal Color32[] GetLeaveData(BlockSide side)
		{
			return GetMaskData(leaves[(int)side], side);
		}

		internal Color32[] GetSnowData(BlockSide side)
		{
			return GetMaskData(GetSnow(side), side);
		}

		private Color32[] GetMaskData(SideData mask, BlockSide side)
		{
			var main = sides[(int)side];
			mask.flipDiagonal = main.flipDiagonal;
			mask.flipHorizontal = main.flipHorizontal;
			mask.flipVertical = main.flipVertical;
			return GetData(mask, side);
		}

		private static Color32[] GetData(SideData data, BlockSide side)
		{
			if (data.texture == null) return null;
			int width = data.texture.width;
			int height = data.texture.height;
			var pixels = data.texture.GetPixels32();

			if (side == BlockSide.Front || side == BlockSide.Left)
				pixels = FlipHorizontal(pixels, width, height);
			if (side == BlockSide.Down)
				pixels = FlipVertical(pixels, width, height);
			if (data.flipHorizontal)
				pixels = FlipHorizontal(pixels, width, height);
			if (data.flipVertical)
				pixels = FlipVertical(pixels, width, height);
			if (data.flipDiagonal && width == height)
				pixels = FlipDiagonal(pixels, width);
			return pixels;
		}

		private static Color32[] FlipHorizontal(Color32[] source, int width, int height)
		{
			var result = new Color32[source.Length];
			for (int y = 0; y < height; y++)
				for (int x = 0; x < width; x++)
					result[x + y * width] = source[width - 1 - x + y * width];
			return result;
		}

		private static Color32[] FlipVertical(Color32[] source, int width, int height)
		{
			var result = new Color32[source.Length];
			for (int y = 0; y < height; y++)
				for (int x = 0; x < width; x++)
					result[x + y * width] = source[x + (height - 1 - y) * width];
			return result;
		}

		private static Color32[] FlipDiagonal(Color32[] source, int size)
		{
			var result = new Color32[source.Length];
			for (int y = 0; y < size; y++)
				for (int x = 0; x < size; x++)
					result[x + y * size] = source[y + x * size];
			return result;
		}

		public enum BlockSide
		{
			Left, Right,
			Down, Up,
			Back, Front
		}

		[Serializable]
		public struct SideData
		{
			public Texture2D texture;
			public bool flipDiagonal;
			public bool flipHorizontal;
			public bool flipVertical;
			public bool randomFlipDiagonal;
			public bool randomFlipHorizontal;
			public bool randomFlipVertical;
		}
	}

	[InitializeOnLoad]
	public static class BlockTextureIconDrawer
	{
		static BlockTextureIconDrawer()
		{
			EditorApplication.projectWindowItemOnGUI += OnProjectGUI;
		}

		static void OnProjectGUI(string guid, Rect rect)
		{
			string path = AssetDatabase.GUIDToAssetPath(guid);
			var obj = AssetDatabase.LoadAssetAtPath<Object>(path);

			if (obj is not BlockTexture block)
				return;
			var S = block.GetSide(BlockTexture.BlockSide.Back);
			Texture2D icon = S.texture;
			if (icon == null)
				return;

			// Unity-scale-aware size
			float size = rect.height; // ключевой момент
			Rect iconRect;
			if (size == 16) iconRect = new Rect(rect.x + 3, rect.y, size, size);
			else iconRect = new Rect(rect.x + 3, rect.y, size - 15, size - 15);
			GUI.DrawTexture(iconRect, icon, ScaleMode.ScaleToFit);
		}
	}

	public class BlockTextureImportSettings : AssetPostprocessor
	{
		private void OnPreprocessTexture()
		{
			const string folder = "Assets/Editor/Data/Textures/Blocks/";
			if (!assetPath.Replace('\\', '/').StartsWith(folder, StringComparison.OrdinalIgnoreCase)) return;

			var importer = (TextureImporter)assetImporter;
			importer.filterMode = FilterMode.Point;
			importer.isReadable = true;
			importer.mipmapEnabled = true;
			importer.textureCompression = TextureImporterCompression.Uncompressed;
			importer.wrapMode = TextureWrapMode.Clamp;
		}
	}

	public class BlockTextureEditorWindow : EditorWindow
	{
		private BlockTexture asset;
		private Vector3[] p = new Vector3[8];
		private Vector2 rot = new Vector2(0.5f, 0.25f);
		private bool dragging;
		private Vector2 lastMouse;
		private Vector2 firstMouse;
		private Material mat;
		private Texture2D checkerBackground;
		private Texture2D transparentMask;

		[MenuItem("Tools/Block Texture Window")]
		public static void Open()
		{
			GetWindow<BlockTextureEditorWindow>("BlockTexture Editor");
		}

		private void OnEnable()
		{
			mat = new Material(Shader.Find("Hidden/MineTools/BlockTextureMaskPreview"))
			{
				hideFlags = HideFlags.HideAndDontSave
			};
			transparentMask = new Texture2D(1, 1, TextureFormat.RGBA32, false, true)
			{
				name = "BlockTexture Transparent Mask",
				filterMode = FilterMode.Point,
				wrapMode = TextureWrapMode.Clamp,
				hideFlags = HideFlags.HideAndDontSave
			};
			transparentMask.SetPixel(0, 0, new Color(0, 0, 0, 0));
			transparentMask.Apply(false, true);

			checkerBackground = new Texture2D(16, 16, TextureFormat.RGBA32, false, true)
			{
				name = "BlockTexture Preview Checker",
				filterMode = FilterMode.Point,
				wrapMode = TextureWrapMode.Repeat,
				hideFlags = HideFlags.HideAndDontSave
			};
			var pixels = new Color32[16 * 16];
			for (int y = 0; y < 16; y++)
				for (int x = 0; x < 16; x++)
					pixels[x + y * 16] = ((x + y) & 1) == 0
						? new Color32(82, 82, 82, 255)
						: new Color32(104, 104, 104, 255);
			checkerBackground.SetPixels32(pixels);
			checkerBackground.Apply(false, true);
		}

		private void OnDestroy()
		{
			if (checkerBackground != null) DestroyImmediate(checkerBackground);
			if (transparentMask != null) DestroyImmediate(transparentMask);
			if (mat != null) DestroyImmediate(mat);
		}

		public void SetAsset(BlockTexture bt)
		{
			asset = bt;
			if (mat == null) mat = new Material(Shader.Find("Hidden/MineTools/BlockTextureMaskPreview"));
			Repaint();
		}

		void OnGUI()
		{
			if (checkerBackground != null)
				GUI.DrawTexture(new Rect(0, 0, position.width, position.height), checkerBackground, ScaleMode.StretchToFill, false);

			asset = EditorGUILayout.ObjectField(asset, typeof(BlockTexture), false) as BlockTexture;
			if (asset != null)
			{
				EditorGUI.BeginChangeCheck();
				var leafTint = EditorGUILayout.ColorField("Leaf Tint", asset.leafTint);
				if (EditorGUI.EndChangeCheck())
				{
					Undo.RecordObject(asset, "Change Leaf Tint");
					asset.leafTint = leafTint;
					EditorUtility.SetDirty(asset);
				}
			}
			EditorGUILayout.LabelField("rotation: " + rot);
			if (asset == null)
			{
				return;
			}

			Event e = Event.current;

			if (e.type == EventType.MouseDown && e.button == 0)
			{
				dragging = true;
				lastMouse = e.mousePosition;
				firstMouse = e.mousePosition;
			}

			if (e.type == EventType.MouseUp && e.button == 0)
			{
				dragging = false;
			}

			if (dragging && e.type == EventType.MouseDrag)
			{
				Vector2 delta = e.mousePosition - lastMouse;

				rot.x -= 0.006f * delta.x;
				rot.y += 0.009f * delta.y;
				rot.x = (rot.x + (Mathf.PI * 2)) % (Mathf.PI * 2);
				rot.y = Mathf.Clamp(rot.y, -0.6f, 0.6f);

				lastMouse = e.mousePosition;

				Repaint();
			}

			for (int i = 0; i < 4; i++)
			{
				p[i].x = Mathf.Sin(rot.x + 1.5707964f * i - 2.3561945f) * 0.70710677f;
				p[i + 4].x = p[i].x;
				p[i].z = Mathf.Cos(rot.x + 1.5707964f * i - 2.3561945f) * 0.70710677f;
				p[i + 4].z = p[i].z;
				p[i].y = 0.5f;
				p[i + 4].y = -0.5f;
			}

			var size = Mathf.Min(position.width, position.height);
			Vector2 center = position.size / 2;

			Handles.color = Color.red;
			for (int i = 0; i < 8; i++)
			{
				var a = Mathf.Atan2(p[i].y, p[i].z);
				var d = new Vector2(p[i].y, p[i].z).magnitude;
				p[i].y = Mathf.Sin(a + rot.y) * d;

				p[i].x *= size / 2;
				p[i].y *= -size / 2;
				p[i].x += center.x;
				p[i].y += center.y;
				p[i].z = 0;
			}

			Handles.color = Color.black;
			DrawSide(e, BlockTexture.BlockSide.Left, 5, 1, 0, 4);
			DrawSide(e, BlockTexture.BlockSide.Right, 7, 3, 2, 6);
			DrawSide(e, BlockTexture.BlockSide.Down, 5, 4, 7, 6);
			DrawSide(e, BlockTexture.BlockSide.Up, 0, 1, 2, 3);
			DrawSide(e, BlockTexture.BlockSide.Back, 4, 0, 3, 7);
			DrawSide(e, BlockTexture.BlockSide.Front, 6, 2, 1, 5);

			Handles.color = Color.black;
			Handles.DrawAAPolyLine(size / 40, center, (Vector3)center + (p[3] - p[0]) / 4);
			Handles.DrawAAPolyLine(size / 40, center, (Vector3)center + (p[0] - p[4]) / 4);
			Handles.DrawAAPolyLine(size / 40, center, (Vector3)center + (p[1] - p[0]) / 4);


			Handles.color = Color.red;
			Handles.DrawAAPolyLine(size / 50, center, (Vector3)center + (p[3] - p[0]) / 4);
			Handles.color = Color.green;
			Handles.DrawAAPolyLine(size / 50, center, (Vector3)center + (p[0] - p[4]) / 4);
			Handles.color = Color.blue;
			Handles.DrawAAPolyLine(size / 50, center, (Vector3)center + (p[1] - p[0]) / 4);


			Handles.EndGUI();
		}

		private void DrawSide(Event e, BlockTexture.BlockSide side, int a, int b, int c, int d)
		{
			if ((p[b].x - p[a].x) * (p[c].y - p[a].y) - (p[b].y - p[a].y) * (p[c].x - p[a].x) < 0f) return;

			var s = asset.GetSide(side);
			mat.SetTexture("_MainTex", s.texture == null ? Texture2D.blackTexture : s.texture);
			var mask = asset.GetLeave(side);
			mat.SetTexture("_MaskTex", mask.texture == null ? transparentMask : mask.texture);
			mat.SetTexture("_SnowTex", asset.GetSnow(side).texture ?? transparentMask);
			mat.SetColor("_LeafTint", asset.leafTint);
			mat.SetColor("_BiomeLeafColor", new Color(0.45f, 1f, 0.45f, 1f));
			GL.PushMatrix();
			mat.SetPass(0);
			GL.LoadPixelMatrix();

			GL.Begin(GL.TRIANGLES);
			var uv = new Vector2[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };

			if (s.flipHorizontal)
			{
				var t = uv[0];
				uv[0] = uv[3];
				uv[3] = t;
				t = uv[1];
				uv[1] = uv[2];
				uv[2] = t;
			}

			if (s.flipVertical)
			{
				var t = uv[0];
				uv[0] = uv[1];
				uv[1] = t;
				t = uv[3];
				uv[3] = uv[2];
				uv[2] = t;
			}

			if (s.flipDiagonal)
			{
				var t = uv[1];
				uv[1] = uv[3];
				uv[3] = t;
			}

			// два треугольника (0-1-2, 0-2-3)
			DrawTri1(p[a], p[b], p[c], uv[0], uv[1], uv[2]);
			DrawTri2(p[c], p[d], p[a], uv[2], uv[3], uv[0]);

			GL.End();
			GL.PopMatrix();

			//lines
			Handles.DrawLine(p[a], p[b]);
			Handles.DrawLine(p[b], p[c]);
			Handles.DrawLine(p[c], p[d]);
			Handles.DrawLine(p[d], p[a]);

			var center = (p[a] + p[c]) / 2;
			var changed = false;

			Rect rect = new Rect(center.x - 18, center.y - 28, 16, 16);
			EditorGUI.DrawRect(rect, s.flipDiagonal ? Color.green : Color.gray);
			if (GUI.Button(rect, " D", GUIStyle.none))
			{
				Undo.RecordObject(asset, "Flip Diagonal");
				s.flipDiagonal = !s.flipDiagonal;
				asset.SetSide(side, s);
				EditorUtility.SetDirty(asset);
				changed = true;
			}

			rect = new Rect(center.x - 18, center.y - 8, 16, 16);
			EditorGUI.DrawRect(rect, s.flipHorizontal ? Color.green : Color.gray);
			if (GUI.Button(rect, " H", GUIStyle.none))
			{
				Undo.RecordObject(asset, "Flip Horizontal");
				s.flipHorizontal = !s.flipHorizontal;
				asset.SetSide(side, s);
				EditorUtility.SetDirty(asset);
				changed = true;
			}

			rect = new Rect(center.x - 18, center.y + 12, 16, 16);
			EditorGUI.DrawRect(rect, s.flipVertical ? Color.green : Color.gray);
			if (GUI.Button(rect, " V", GUIStyle.none))
			{
				Undo.RecordObject(asset, "Flip Vertical");
				s.flipVertical = !s.flipVertical;
				asset.SetSide(side, s);
				EditorUtility.SetDirty(asset);
				changed = true;
			}

			rect = new Rect(center.x + 2, center.y - 28, 16, 16);
			EditorGUI.DrawRect(rect, s.randomFlipDiagonal ? Color.green : Color.gray);
			if (GUI.Button(rect, "RD", GUIStyle.none))
			{
				Undo.RecordObject(asset, "Flip Diagonal");
				s.randomFlipDiagonal = !s.randomFlipDiagonal;
				asset.SetSide(side, s);
				EditorUtility.SetDirty(asset);
				changed = true;
			}

			rect = new Rect(center.x + 2, center.y - 8, 16, 16);
			EditorGUI.DrawRect(rect, s.randomFlipHorizontal ? Color.green : Color.gray);
			if (GUI.Button(rect, "RH", GUIStyle.none))
			{
				Undo.RecordObject(asset, "Flip Horizontal");
				s.randomFlipHorizontal = !s.randomFlipHorizontal;
				asset.SetSide(side, s);
				EditorUtility.SetDirty(asset);
				changed = true;
			}

			rect = new Rect(center.x + 2, center.y + 12, 16, 16);
			EditorGUI.DrawRect(rect, s.randomFlipVertical ? Color.green : Color.gray);
			if (GUI.Button(rect, "RV", GUIStyle.none))
			{
				Undo.RecordObject(asset, "Flip Vertical");
				s.randomFlipVertical = !s.randomFlipVertical;
				asset.SetSide(side, s);
				EditorUtility.SetDirty(asset);
				changed = true;
			}


			bool sideClicked = !changed &&
				IsInside(p[a], p[b], p[c], p[d], Event.current.mousePosition) &&
				e.type == EventType.MouseUp &&
				(e.button == 1 || e.button == 2 || (e.button == 0 && firstMouse == e.mousePosition));
			if (sideClicked)
			{
				bool selectMask = e.button == 1;
				bool selectSnow = e.button == 2;
				TexturePickerWindow.Open(tex =>
				{
					Undo.RecordObject(asset, selectSnow ? "Change Snow Mask" : selectMask ? "Change Biome Mask" : "Change Block Texture");
					if (selectSnow)
					{
						var mask = asset.GetSnow(side);
						mask.texture = tex;
						asset.SetSnow(side, mask);
					}
					else if (selectMask)
					{
						var mask = asset.GetLeave(side);
						mask.texture = tex;
						asset.SetLeave(side, mask);
					}
					else
					{
						var main = asset.GetSide(side);
						main.texture = tex;
						asset.SetSide(side, main);
					}
					EditorUtility.SetDirty(asset);
					Repaint();
				});
			}
		}

		bool IsInside(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Vector2 p)
		{
			float Cross(Vector2 v1, Vector2 v2, Vector2 v3)
			{
				return (v2.x - v1.x) * (v3.y - v1.y) - (v2.y - v1.y) * (v3.x - v1.x);
			}

			float c1 = Cross(a, b, p);
			float c2 = Cross(b, c, p);
			float c3 = Cross(c, d, p);
			float c4 = Cross(d, a, p);

			bool hasNeg = (c1 < 0) || (c2 < 0) || (c3 < 0) || (c4 < 0);
			bool hasPos = (c1 > 0) || (c2 > 0) || (c3 > 0) || (c4 > 0);

			return !(hasNeg && hasPos);
		}

		void DrawTri1(Vector2 a, Vector2 b, Vector2 c, Vector2 uv1, Vector2 uv2, Vector2 uv3)
		{
			GL.TexCoord2(uv1.x, uv1.y); GL.Vertex3(a.x, a.y, 0);
			GL.TexCoord2(uv2.x, uv2.y); GL.Vertex3(b.x, b.y, 0);
			GL.TexCoord2(uv3.x, uv3.y); GL.Vertex3(c.x, c.y, 0);
		}
		void DrawTri2(Vector2 a, Vector2 b, Vector2 c, Vector2 uv1, Vector2 uv2, Vector2 uv3)
		{
			GL.TexCoord2(uv1.x, uv1.y); GL.Vertex3(a.x, a.y, 0);
			GL.TexCoord2(uv2.x, uv2.y); GL.Vertex3(b.x, b.y, 0);
			GL.TexCoord2(uv3.x, uv3.y); GL.Vertex3(c.x, c.y, 0);
		}
	}

	public class TexturePickerWindow : EditorWindow
	{
		private static System.Action<Texture2D> onSelect;
		private Texture2D[] textures;
		private Vector2 scrollPosition;
		private float previewScale = 1f;

		private static readonly string targetPath = "Assets/Editor/Data/Textures/Blocks";

		private string hoveredName = "";
		private Texture2D hoveredTexture = null;

		public static void Open(System.Action<Texture2D> callback)
		{
			onSelect = callback;

			var window = GetWindow<TexturePickerWindow>("Texture Picker");
			window.minSize = new Vector2(300, 400);

			window.LoadTextures();
			window.ShowUtility();
		}

		private void LoadTextures()
		{
			string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { targetPath });

			textures = new Texture2D[guids.Length + 1];

			for (int i = 0; i < guids.Length; i++)
			{
				string path = AssetDatabase.GUIDToAssetPath(guids[i]);
				ConfigureBlockTexture(path);
				textures[i + 1] = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
			}
		}

		private static void ConfigureBlockTexture(string path)
		{
			var importer = AssetImporter.GetAtPath(path) as TextureImporter;
			if (importer == null) return;

			bool changed = importer.filterMode != FilterMode.Point ||
				!importer.isReadable ||
				!importer.mipmapEnabled ||
				importer.textureCompression != TextureImporterCompression.Uncompressed ||
				importer.wrapMode != TextureWrapMode.Clamp;
			if (!changed) return;

			importer.filterMode = FilterMode.Point;
			importer.isReadable = true;
			importer.mipmapEnabled = true;
			importer.textureCompression = TextureImporterCompression.Uncompressed;
			importer.wrapMode = TextureWrapMode.Clamp;
			importer.SaveAndReimport();
		}

		private void OnGUI()
		{
			if (textures == null)
			{
				GUILayout.Label("No textures found.");
				return;
			}

			Event e = Event.current;
			if (e.type == EventType.ScrollWheel && (e.modifiers & EventModifiers.Control) != 0)
			{
				previewScale = Mathf.Clamp(previewScale - e.delta.y * 0.08f, 0.55f, 2.5f);
				e.Use();
				Repaint();
			}

			int size = Mathf.RoundToInt(32f * previewScale);
			int columns = Mathf.Max(1, (int)(position.width - 3) / (size + 3));

			hoveredTexture = null;
			hoveredName = "";

			scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition, false, true);
			for (int i = 0; i < textures.Length; i++)
			{
				if (i % columns == 0)
					EditorGUILayout.BeginHorizontal();

				var tex = textures[i];

				if (tex != null)
				{
					Rect r = GUILayoutUtility.GetRect(size, size);

					if (GUI.Button(r, tex))
					{
						onSelect?.Invoke(tex);
						Close();
					}

					if (r.Contains(e.mousePosition))
					{
						hoveredTexture = tex;
						hoveredName = tex.name;
					}
				}
				else
				{
					Rect r = GUILayoutUtility.GetRect(size, size);
					if (GUI.Button(r, "∅"))
					{
						onSelect?.Invoke(null);
						Close();
					}
					if (r.Contains(e.mousePosition)) hoveredName = "null";
				}

				bool isLastInRow = (i % columns == columns - 1);
				bool isLastItem = (i == textures.Length - 1);

				if (isLastInRow || isLastItem)
					EditorGUILayout.EndHorizontal();
			}
			EditorGUILayout.EndScrollView();

			DrawHoverTooltip();
			Repaint(); // чтобы tooltip двигался за мышью
		}

		private void DrawHoverTooltip()
		{
			if (string.IsNullOrEmpty(hoveredName))
				return;

			Vector2 mouse = Event.current.mousePosition;
			Vector2 size = GUI.skin.box.CalcSize(new GUIContent(hoveredName));

			Rect rect = new Rect(
				mouse.x + 12,
				mouse.y - size.y - 18,
				size.x + 8,
				size.y + 6
			);

			// Если не помещается справа — показываем слева
			if (rect.xMax > position.width)
				rect.x = mouse.x - rect.width - 12;

			// Если не помещается сверху — показываем снизу
			if (rect.y < 0)
				rect.y = mouse.y + 18;

			// Если всё равно вылезает — прижимаем к границам
			rect.x = Mathf.Clamp(rect.x, 0, position.width - rect.width);
			rect.y = Mathf.Clamp(rect.y, 0, position.height - rect.height);

			GUI.Box(rect, hoveredName);
		}
	}

	[InitializeOnLoad]
	public static class BlockTextureDoubleClickOpener
	{
		static BlockTextureDoubleClickOpener()
		{
			EditorApplication.projectWindowItemOnGUI += OnProjectGUI;
		}

		static void OnProjectGUI(string guid, Rect rect)
		{
			Event e = Event.current;
			if (e == null) return;

			if (e.type == EventType.MouseDown && e.clickCount == 2 && rect.Contains(e.mousePosition))
			{
				string path = AssetDatabase.GUIDToAssetPath(guid);
				Object obj = AssetDatabase.LoadAssetAtPath<Object>(path);

				if (obj is BlockTexture bt)
				{
					var window = EditorWindow.GetWindow<BlockTextureEditorWindow>("BlockTexture Editor");
					window.SetAsset(bt);

					e.Use();
				}
			}
		}
	}
}
