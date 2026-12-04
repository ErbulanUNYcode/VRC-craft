using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

namespace VRC_MINE.Tools
{
	[CreateAssetMenu(fileName = "MineStructureAtlas", menuName = "MineTools/Structures/MineStructureAtlas")]
	public class MineStructureAtlas : ScriptableObject
	{
		[SerializeField] private Vector2Int atlasSize = Vector2Int.one;
		[SerializeField] private MineStructure[] structures = new MineStructure[0];
		[SerializeField] private Vector2Int[] structurePositions = new Vector2Int[0];
		[SerializeField] private Vector2Int[] rotatedStructurePositions = new Vector2Int[0];
		[SerializeField] private string[] biomeNames = new string[0];
		[SerializeField] private int[] biomeProbabilities = new int[0];
		[SerializeField] private int[] rotatedBiomeProbabilities = new int[0];

		private void OnValidate()
		{
			atlasSize = new Vector2Int(256, Mathf.Max(1, atlasSize.y));
			if (biomeProbabilities != null)
				for (int i = 0; i < biomeProbabilities.Length; i++)
					biomeProbabilities[i] = Mathf.Clamp(biomeProbabilities[i], 0, 256);
		}

		public Vector2Int AtlasSize
		{
			get { return atlasSize; }
			set { atlasSize = new Vector2Int(256, Mathf.Max(1, value.y)); }
		}

		public MineStructure[] Structures
		{
			get { return structures; }
			set { structures = value; }
		}

		public Vector2Int[] StructurePositions
		{
			get { return structurePositions; }
			set { structurePositions = value; }
		}

		public Vector2Int[] RotatedStructurePositions => rotatedStructurePositions;
		public int[] RotatedBiomeProbabilities => rotatedBiomeProbabilities;

		public string[] BiomeNames
		{
			get { return biomeNames; }
			set { biomeNames = value ?? new string[0]; }
		}

		public int[] BiomeProbabilities
		{
			get { return biomeProbabilities; }
			set { biomeProbabilities = value ?? new int[0]; }
		}
	}

	[CustomEditor(typeof(MineStructureAtlas))]
	public class MineStructureAtlasEditor : Editor
	{
		private Texture2D preview;
		private (MineStructure structure, Vector2Int position, Vector2Int rotatedPosition, bool rotationOnly, bool extraRotation, int dirtyCount)[] previewEntries;
		private Texture2D checkerTexture;
		private int lastBiomeCount = -1;
		private int lastProbabilityStructureCount = -1;
		private int draggedStructure = -1;
		private bool draggedRotation;
		private Vector2Int dragOffset;
		private int selectedBioIndex;
		private string hoveredStructureName;
		private GUIStyle structureHoverTooltipStyle;
		private const int snapDistance = 2;
		private readonly Dictionary<int, CachedStructurePreview> structurePreviewCache =
			new Dictionary<int, CachedStructurePreview>();

		private sealed class CachedStructurePreview
		{
			public int dirtyCount;
			public Vector3Int size;
			public Color32[] pixels;
			public Color32[] rotatedPixels;
		}

		private void SyncBiomeProbabilities(
			SerializedProperty biomeNamesProperty,
			SerializedProperty structuresProperty,
			SerializedProperty probabilitiesProperty,
			bool updateCounts)
		{
			int biomeCount = biomeNamesProperty.arraySize;
			int structureCount = structuresProperty.arraySize;
			int oldBiomeCount = lastBiomeCount >= 0 ? lastBiomeCount : biomeCount;
			int oldStructureCount = lastProbabilityStructureCount >= 0
				? lastProbabilityStructureCount
				: (oldBiomeCount > 0 && probabilitiesProperty.arraySize % oldBiomeCount == 0
					? probabilitiesProperty.arraySize / oldBiomeCount
					: 0);
			int[] oldValues = new int[probabilitiesProperty.arraySize];
			for (int i = 0; i < oldValues.Length; i++)
				oldValues[i] = probabilitiesProperty.GetArrayElementAtIndex(i).intValue;

			probabilitiesProperty.arraySize = biomeCount * structureCount;
			for (int biomeIndex = 0; biomeIndex < biomeCount; biomeIndex++)
				for (int structureIndex = 0; structureIndex < structureCount; structureIndex++)
				{
					int oldIndex = biomeIndex * oldStructureCount + structureIndex;
					int value = oldBiomeCount > biomeIndex && structureIndex < oldStructureCount &&
						oldIndex >= 0 && oldIndex < oldValues.Length
						? oldValues[oldIndex]
						: 0;
					probabilitiesProperty
						.GetArrayElementAtIndex(biomeIndex * structureCount + structureIndex)
						.intValue = Mathf.Clamp(value, 0, 256);
				}

			if (updateCounts)
			{
				lastBiomeCount = biomeCount;
				lastProbabilityStructureCount = structureCount;
			}
		}

		public override void OnInspectorGUI()
		{
			serializedObject.Update();
			var sizeProperty = serializedObject.FindProperty("atlasSize");
			var atlasSize = sizeProperty.vector2IntValue;
			atlasSize.x = 256;
			atlasSize.y = Mathf.Max(1, EditorGUILayout.IntField("Atlas Height", Mathf.Max(1, atlasSize.y)));
			sizeProperty.vector2IntValue = atlasSize;
			var structuresProperty = serializedObject.FindProperty("structures");
			var occupiedSlots = new bool[structuresProperty.arraySize];
			for (int i = 0; i < occupiedSlots.Length; i++)
				occupiedSlots[i] = structuresProperty.GetArrayElementAtIndex(i).objectReferenceValue != null;
			EditorGUILayout.PropertyField(structuresProperty, new GUIContent("Structures"), true);
			var biomeNamesProperty = serializedObject.FindProperty("biomeNames");
			EditorGUILayout.PropertyField(biomeNamesProperty, new GUIContent("Biomes"), true);
			var biomeProbabilitiesProperty = serializedObject.FindProperty("biomeProbabilities");
			SyncBiomeProbabilities(biomeNamesProperty, structuresProperty, biomeProbabilitiesProperty, false);
			SyncBiomeProbabilities(biomeNamesProperty, structuresProperty,
				serializedObject.FindProperty("rotatedBiomeProbabilities"), true);
			if (biomeNamesProperty.arraySize > 0)
			{
				selectedBioIndex = Mathf.Clamp(selectedBioIndex, 0, biomeNamesProperty.arraySize - 1);
				var biomeNames = new string[biomeNamesProperty.arraySize];
				for (int i = 0; i < biomeNames.Length; i++)
					biomeNames[i] = biomeNamesProperty.GetArrayElementAtIndex(i).stringValue;
				selectedBioIndex = EditorGUILayout.Popup("Selected Biome", selectedBioIndex, biomeNames);
			}
			var positionsProperty = serializedObject.FindProperty("structurePositions");
			if (positionsProperty.arraySize != structuresProperty.arraySize)
				positionsProperty.arraySize = structuresProperty.arraySize;
			for (int i = 0; i < structuresProperty.arraySize; i++)
			{
				if (i < occupiedSlots.Length && occupiedSlots[i]) continue;
				if (!(structuresProperty.GetArrayElementAtIndex(i).objectReferenceValue is MineStructure structure)) continue;
				var footprint = GetStructureSize(structure);
				positionsProperty.GetArrayElementAtIndex(i).vector2IntValue = new Vector2Int(
					Mathf.Max(0, atlasSize.x - footprint.x),
					Mathf.Clamp(atlasSize.y - footprint.y, 0, Mathf.Max(0, 255 - biomeNamesProperty.arraySize)));
			}
			var rotatedPositionsProperty = serializedObject.FindProperty("rotatedStructurePositions");
			int oldRotatedCount = rotatedPositionsProperty.arraySize;
			if (oldRotatedCount != structuresProperty.arraySize)
			{
				rotatedPositionsProperty.arraySize = structuresProperty.arraySize;
				for (int i = oldRotatedCount; i < rotatedPositionsProperty.arraySize; i++)
					rotatedPositionsProperty.GetArrayElementAtIndex(i).vector2IntValue = Vector2Int.zero;
			}

			var size = sizeProperty.vector2IntValue;
			var clampedSize = new Vector2Int(Mathf.Max(1, size.x), Mathf.Max(1, size.y));
			if (size != clampedSize)
				sizeProperty.vector2IntValue = clampedSize;
			serializedObject.ApplyModifiedProperties();

			var biome = (MineStructureAtlas)target;
			var minimumAtlasSize = GetMinimumAtlasSize(biome);
			var currentAtlasSize = biome.AtlasSize;
			var constrainedAtlasSize = new Vector2Int(
				256,
				Mathf.Max(currentAtlasSize.y, minimumAtlasSize.y));
			if (currentAtlasSize != constrainedAtlasSize)
			{
				sizeProperty.vector2IntValue = constrainedAtlasSize;
				serializedObject.ApplyModifiedProperties();
			}
			EnsurePreview(biome);
			if (biome.AtlasSize.x <= 0 || biome.AtlasSize.y <= 0)
				return;

			if (preview == null || preview.width != biome.AtlasSize.x || preview.height != biome.AtlasSize.y)
			{
				if (preview != null) DestroyImmediate(preview);
				preview = new Texture2D(biome.AtlasSize.x, biome.AtlasSize.y, TextureFormat.RGBA32, false);
				preview.name = "MineStructureAtlas Preview";
				preview.hideFlags = HideFlags.HideAndDontSave;
				preview.SetPixels(new Color[biome.AtlasSize.x * biome.AtlasSize.y]);
				preview.Apply(false, false);
			}
			if (checkerTexture == null)
			{
				checkerTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
				checkerTexture.hideFlags = HideFlags.HideAndDontSave;
				checkerTexture.filterMode = FilterMode.Point;
				checkerTexture.wrapMode = TextureWrapMode.Repeat;
				checkerTexture.SetPixels(new[]
				{
					new Color(0.28f, 0.28f, 0.28f, 1), new Color(0.36f, 0.36f, 0.36f, 1),
					new Color(0.36f, 0.36f, 0.36f, 1), new Color(0.28f, 0.28f, 0.28f, 1)
				});
				checkerTexture.Apply(false, false);
			}

			EditorGUILayout.Space(8);
			EditorGUILayout.LabelField("Preview", EditorStyles.boldLabel);
			var rect = GUILayoutUtility.GetAspectRect((float)biome.AtlasSize.x / biome.AtlasSize.y);
			HandleStructureDragging(biome, rect);
			GUI.DrawTextureWithTexCoords(rect, checkerTexture, new Rect(0, 0, rect.width / 8, rect.height / 8));
			if (preview != null)
				GUI.DrawTextureWithTexCoords(rect, preview, new Rect(0, 0, 1, 1));
			var structureBorderColor = new Color(1, 1, 1, 0.45f);
			var layerBorderColor = new Color(1, 1, 1, 0.22f);
			var usedStructureColor = new Color(0f, 1f, 0f, 0.10f);
			var unusedStructureColor = new Color(1f, 0f, 0f, 0.10f);
			hoveredStructureName = null;
			var structureLabelStyle = new GUIStyle(EditorStyles.miniLabel)
			{
				fontSize = 14,
				clipping = TextClipping.Clip
			};
			structureLabelStyle.normal.textColor = Color.white;
			for (int i = 0; i < biome.Structures.Length; i++)
			for (int variant = 0; variant < 2; variant++)
			{
				bool rotated = variant == 1;
				if (biome.Structures[i] == null || (rotated && !biome.Structures[i].AllowRotation)) continue;
				var structureSize = GetStructureSize(biome.Structures[i]);
				var position = rotated ? biome.RotatedStructurePositions[i] : biome.StructurePositions[i];
				var structureRect = new Rect(
					rect.x + (float)position.x / biome.AtlasSize.x * rect.width,
					rect.y + (float)(biome.AtlasSize.y - position.y - structureSize.y) / biome.AtlasSize.y * rect.height,
					(float)structureSize.x / biome.AtlasSize.x * rect.width,
					(float)structureSize.y / biome.AtlasSize.y * rect.height);
				int probability = GetSelectedProbability(i, biome.Structures.Length, rotated);
				EditorGUI.DrawRect(
					structureRect,
					probability > 0 ? usedStructureColor : unusedStructureColor);
				EditorGUI.DrawRect(new Rect(structureRect.x, structureRect.y, structureRect.width, 1), structureBorderColor);
				EditorGUI.DrawRect(new Rect(structureRect.x, structureRect.yMax - 1, structureRect.width, 1), structureBorderColor);
				EditorGUI.DrawRect(new Rect(structureRect.x, structureRect.y, 1, structureRect.height), structureBorderColor);
				EditorGUI.DrawRect(new Rect(structureRect.xMax - 1, structureRect.y, 1, structureRect.height), structureBorderColor);

				var structureSerialized = new SerializedObject(biome.Structures[i]);
				var structureDimensions = structureSerialized.FindProperty("size").vector3IntValue;
				bool rotatedLayout = rotated || biome.Structures[i].RotationOnly;
				int layerCount = rotatedLayout ? structureDimensions.x : structureDimensions.z;
				int layerWidth = rotatedLayout ? structureDimensions.z : structureDimensions.x;
				for (int layer = 1; layer < layerCount; layer++)
				{
					float layerX = rect.x +
						(float)(position.x + layer * layerWidth) /
						biome.AtlasSize.x * rect.width;
					EditorGUI.DrawRect(
						new Rect(layerX, structureRect.y, 1f, structureRect.height),
						layerBorderColor);
				}

				if (structureRect.Contains(Event.current.mousePosition))
					hoveredStructureName = biome.Structures[i].name + (rotated ? " (90°)" : "");

				var probabilityRect = new Rect(
					structureRect.x + 2,
					structureRect.y + 1,
					Mathf.Max(0, structureRect.width - 4),
					17);
				GUI.Label(
					probabilityRect,
					rotated ? "90° · " + probability : probability.ToString(),
					structureLabelStyle);
			}
			DrawStructureHoverTooltip(rect);
			var borderColor = new Color(1, 1, 1, 0.45f);
			EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, 1), borderColor);
			EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - 1, rect.width, 1), borderColor);
			EditorGUI.DrawRect(new Rect(rect.x, rect.y, 1, rect.height), borderColor);
			EditorGUI.DrawRect(new Rect(rect.xMax - 1, rect.y, 1, rect.height), borderColor);

			GUILayout.Space(10);
			float availableButtonWidth = Mathf.Max(120, EditorGUIUtility.currentViewWidth - 32);
			float buttonWidth = Mathf.Min(360, availableButtonWidth);
			float buttonHeight = buttonWidth / 4;
			var buildButtonStyle = new GUIStyle(GUI.skin.button)
			{
				fontSize = Mathf.Clamp(Mathf.RoundToInt(buttonHeight * 0.35f), 12, 28),
				alignment = TextAnchor.MiddleCenter
			};
			GUILayout.BeginHorizontal();
			GUILayout.FlexibleSpace();
			bool buildClicked = GUILayout.Button("Build", buildButtonStyle, GUILayout.Width(buttonWidth), GUILayout.Height(buttonHeight));
			GUILayout.FlexibleSpace();
			GUILayout.EndHorizontal();
			if (buildClicked)
				BuildAtlas(biome);
		}

		private void DrawStructureHoverTooltip(Rect previewRect)
		{
			if (string.IsNullOrEmpty(hoveredStructureName))
				return;

			if (Event.current.type == EventType.MouseMove)
				Repaint();

			Vector2 mouse = Event.current.mousePosition;
			if (structureHoverTooltipStyle == null)
			{
				structureHoverTooltipStyle = new GUIStyle(GUI.skin.label)
				{
					alignment = TextAnchor.MiddleLeft,
					padding = new RectOffset(4, 4, 2, 2),
					clipping = TextClipping.Clip
				};
				structureHoverTooltipStyle.normal.textColor = Color.white;
			}

			Vector2 size = structureHoverTooltipStyle.CalcSize(new GUIContent(hoveredStructureName));
			float tooltipWidth = Mathf.Min(size.x + 8f, previewRect.width);
			Rect tooltipRect = new Rect(
				mouse.x + 12,
				mouse.y - size.y - 18,
				tooltipWidth,
				size.y + 6);

			if (tooltipRect.xMax > previewRect.xMax)
				tooltipRect.x = mouse.x - tooltipRect.width - 12;

			if (tooltipRect.y < previewRect.y)
				tooltipRect.y = mouse.y + 18;

			if (tooltipRect.x >= mouse.x && tooltipRect.y >= mouse.y)
				tooltipRect.x += 20f;

			if (tooltipRect.yMax > previewRect.yMax)
				tooltipRect.y = mouse.y - tooltipRect.height - 18;

			tooltipRect.x = Mathf.Clamp(
				tooltipRect.x,
				previewRect.x,
				Mathf.Max(previewRect.x, previewRect.xMax - tooltipRect.width));
			tooltipRect.y = Mathf.Clamp(
				tooltipRect.y,
				previewRect.y,
				Mathf.Max(previewRect.y, previewRect.yMax - tooltipRect.height));

			EditorGUI.DrawRect(tooltipRect, new Color(0.035f, 0.035f, 0.035f, 0.96f));
			GUI.Label(tooltipRect, hoveredStructureName, structureHoverTooltipStyle);
		}

		private Vector2Int GetStructureSize(MineStructure structure)
		{
			var serialized = new SerializedObject(structure);
			var size = serialized.FindProperty("size").vector3IntValue;
			return new Vector2Int(size.x * size.z, size.y);
		}

		private Vector2Int GetMinimumAtlasSize(MineStructureAtlas biome)
		{
			var minimum = Vector2Int.one;
			for (int i = 0; i < biome.Structures.Length; i++)
			{
				if (biome.Structures[i] == null) continue;
				var size = GetStructureSize(biome.Structures[i]);
				var position = biome.StructurePositions[i];
				minimum.x = Mathf.Max(minimum.x, position.x + size.x);
				minimum.y = Mathf.Max(minimum.y, position.y + size.y);
				if (biome.Structures[i].AllowRotation)
					minimum.y = Mathf.Max(minimum.y, biome.RotatedStructurePositions[i].y + size.y);
			}
			return minimum;
		}


		private static byte RotateBlock(byte id)
		{
			switch (id)
			{
				case 245: return 247;
				case 246: return 248;
				case 247: return 246;
				case 248: return 245;
				default: return id;
			}
		}

		private void HandleStructureDragging(MineStructureAtlas biome, Rect rect)
		{
			var current = Event.current;
			Vector2 mouse = current.mousePosition;
			Vector2Int atlasPosition = new Vector2Int(
				Mathf.FloorToInt((mouse.x - rect.x) / rect.width * biome.AtlasSize.x),
				Mathf.FloorToInt((rect.yMax - mouse.y) / rect.height * biome.AtlasSize.y));

			if (current.type == EventType.MouseDown && current.button == 0 && rect.Contains(mouse))
			{
				for (int i = biome.Structures.Length - 1; i >= 0; i--)
				for (int variant = 1; variant >= 0; variant--)
				{
					bool rotated = variant == 1;
					if (biome.Structures[i] == null || (rotated && !biome.Structures[i].AllowRotation)) continue;
					var size = GetStructureSize(biome.Structures[i]);
					var position = rotated ? biome.RotatedStructurePositions[i] : biome.StructurePositions[i];
					if (atlasPosition.x >= position.x && atlasPosition.x < position.x + size.x &&
						atlasPosition.y >= position.y && atlasPosition.y < position.y + size.y)
					{
						draggedStructure = i;
						draggedRotation = rotated;
						dragOffset = atlasPosition - position;
						current.Use();
						return;
					}
				}
			}

			if (current.type == EventType.ScrollWheel && rect.Contains(mouse))
			{
				for (int i = biome.Structures.Length - 1; i >= 0; i--)
				for (int variant = 1; variant >= 0; variant--)
				{
					bool rotated = variant == 1;
					if (biome.Structures[i] == null || (rotated && !biome.Structures[i].AllowRotation)) continue;
					var size = GetStructureSize(biome.Structures[i]);
					var position = rotated ? biome.RotatedStructurePositions[i] : biome.StructurePositions[i];
					if (atlasPosition.x < position.x || atlasPosition.x >= position.x + size.x ||
						atlasPosition.y < position.y || atlasPosition.y >= position.y + size.y)
						continue;

					int delta = current.delta.y > 0 ? -1 : 1;
					ChangeSelectedProbability(i, biome.Structures.Length, delta, rotated);
					current.Use();
					Repaint();
					return;
				}
			}

			if (draggedStructure >= 0 && current.type == EventType.MouseDrag && rect.Contains(mouse))
			{
				var size = GetStructureSize(biome.Structures[draggedStructure]);
				var position = atlasPosition - dragOffset;
				if (!draggedRotation) SnapStructurePosition(biome, draggedStructure, size, ref position);
				position.x = Mathf.Clamp(position.x, 0, biome.AtlasSize.x - size.x);
				position.y = Mathf.Clamp(position.y, 0, Mathf.Min(
					biome.AtlasSize.y - size.y, 255 - biome.BiomeNames.Length));
				var positions = draggedRotation ? biome.RotatedStructurePositions : biome.StructurePositions;
				if (positions[draggedStructure] != position)
				{
					var positionsProperty = serializedObject.FindProperty(draggedRotation
						? "rotatedStructurePositions" : "structurePositions");
					if (draggedStructure < positionsProperty.arraySize)
					{
						positionsProperty
							.GetArrayElementAtIndex(draggedStructure)
							.vector2IntValue = position;
						serializedObject.ApplyModifiedProperties();
					}
					EditorUtility.SetDirty(target);
					EnsurePreview(biome);
					Repaint();
				}
				current.Use();
			}

			if (current.type == EventType.MouseUp && current.button == 0)
				draggedStructure = -1;
		}

		private struct SnapCandidate
		{
			public int target;
			public int distance;

			public SnapCandidate(int target, int distance)
			{
				this.target = target;
				this.distance = distance;
			}
		}

		private void SnapStructurePosition(MineStructureAtlas biome, int structureIndex, Vector2Int size, ref Vector2Int position)
		{
			var xCandidates = new List<SnapCandidate>();
			var yCandidates = new List<SnapCandidate>();

			for (int i = 0; i < biome.Structures.Length; i++)
			{
				if (i == structureIndex || biome.Structures[i] == null) continue;

				var otherSize = GetStructureSize(biome.Structures[i]);
				var other = biome.StructurePositions[i];

				bool verticalRangesMeet = RangesMeet(
					position.y,
					position.y + size.y,
					other.y,
					other.y + otherSize.y);
				if (verticalRangesMeet)
				{
					AddCandidate(xCandidates, position.x, other.x);
					AddCandidate(xCandidates, position.x, other.x + otherSize.x);
					AddCandidate(xCandidates, position.x, other.x - size.x);
					AddCandidate(xCandidates, position.x, other.x + otherSize.x - size.x);
				}

				bool horizontalRangesMeet = RangesMeet(
					position.x,
					position.x + size.x,
					other.x,
					other.x + otherSize.x);
				if (horizontalRangesMeet)
				{
					AddCandidate(yCandidates, position.y, other.y);
					AddCandidate(yCandidates, position.y, other.y + otherSize.y);
					AddCandidate(yCandidates, position.y, other.y - size.y);
					AddCandidate(yCandidates, position.y, other.y + otherSize.y - size.y);
				}
			}

			if (xCandidates.Count > 0)
				position.x = GetClosestCandidate(xCandidates).target;
			if (yCandidates.Count > 0)
				position.y = GetClosestCandidate(yCandidates).target;
		}

		private void AddCandidate(List<SnapCandidate> candidates, int current, int target)
		{
			int distance = Mathf.Abs(current - target);
			if (distance <= snapDistance)
				candidates.Add(new SnapCandidate(target, distance));
		}

		private SnapCandidate GetClosestCandidate(List<SnapCandidate> candidates)
		{
			SnapCandidate closest = candidates[0];
			for (int i = 1; i < candidates.Count; i++)
				if (candidates[i].distance < closest.distance)
					closest = candidates[i];
			return closest;
		}

		private bool RangesMeet(int firstMin, int firstMax, int secondMin, int secondMax)
		{
			return firstMin <= secondMax + snapDistance &&
				secondMin <= firstMax + snapDistance;
		}

		private int GetSelectedProbability(int structureIndex, int structureCount, bool rotated)
		{
			var biomeNamesProperty = serializedObject.FindProperty("biomeNames");
			var probabilitiesProperty = serializedObject.FindProperty(rotated ? "rotatedBiomeProbabilities" : "biomeProbabilities");
			if (selectedBioIndex < 0 || selectedBioIndex >= biomeNamesProperty.arraySize || structureCount <= 0)
				return 0;

			int index = selectedBioIndex * structureCount + structureIndex;
			if (index < 0 || index >= probabilitiesProperty.arraySize)
				return 0;
			return Mathf.Clamp(probabilitiesProperty.GetArrayElementAtIndex(index).intValue, 0, 256);
		}

		private void ChangeSelectedProbability(int structureIndex, int structureCount, int delta, bool rotated)
		{
			var biomeNamesProperty = serializedObject.FindProperty("biomeNames");
			var probabilitiesProperty = serializedObject.FindProperty(rotated ? "rotatedBiomeProbabilities" : "biomeProbabilities");
			if (selectedBioIndex < 0 || selectedBioIndex >= biomeNamesProperty.arraySize || structureCount <= 0)
				return;

			int index = selectedBioIndex * structureCount + structureIndex;
			if (index < 0 || index >= probabilitiesProperty.arraySize)
				return;

			var probability = probabilitiesProperty.GetArrayElementAtIndex(index);
			probability.intValue = Mathf.Clamp(probability.intValue + delta, 0, 256);
			serializedObject.ApplyModifiedProperties();
			EditorUtility.SetDirty(target);
		}

		private void EnsurePreview(MineStructureAtlas biome)
		{
			int count = biome.Structures.Length;
			bool changed = preview == null || preview.width != biome.AtlasSize.x ||
				preview.height != biome.AtlasSize.y;
			if (previewEntries == null || previewEntries.Length != count)
			{
				previewEntries = new (MineStructure, Vector2Int, Vector2Int, bool, bool, int)[count];
				changed = true;
			}

			for (int i = 0; i < count; i++)
			{
				var structure = biome.Structures[i];
				var entry = (structure, biome.StructurePositions[i], biome.RotatedStructurePositions[i],
					structure != null && structure.RotationOnly, structure != null && structure.AllowRotation,
					structure != null ? EditorUtility.GetDirtyCount(structure) : 0);
				if (previewEntries[i].Equals(entry)) continue;
				previewEntries[i] = entry;
				changed = true;
			}

			if (changed && !RebuildPreview(biome)) previewEntries = null;
		}

		private bool RebuildPreview(MineStructureAtlas biome, Dictionary<BlockTexture, byte> blockIds = null)
		{
			if (preview == null || preview.width != biome.AtlasSize.x || preview.height != biome.AtlasSize.y)
			{
				if (preview != null) DestroyImmediate(preview);
				preview = new Texture2D(biome.AtlasSize.x, biome.AtlasSize.y, TextureFormat.RGBA32, false);
				preview.hideFlags = HideFlags.HideAndDontSave;
				preview.filterMode = FilterMode.Point;
				preview.wrapMode = TextureWrapMode.Clamp;
			}

			var pixels = new Color32[biome.AtlasSize.x * biome.AtlasSize.y];
			var structures = biome.Structures;
			var placements = biome.StructurePositions;
			for (int i = 0; i < structures.Length; i++)
			{
				if (structures[i] == null) continue;
				var structureAsset = structures[i];
				int instanceId = structureAsset.GetInstanceID();
				int dirtyCount = EditorUtility.GetDirtyCount(structureAsset);
				if (!structurePreviewCache.TryGetValue(instanceId, out var cached) ||
					cached.dirtyCount != dirtyCount || blockIds != null)
				{
					if (!BuildStructurePreviewCache(structureAsset, blockIds, out cached))
						return false;
					cached.dirtyCount = dirtyCount;
					structurePreviewCache[instanceId] = cached;
				}

				var size = cached.size;
				var sourcePixels = cached.pixels;
				int width = size.x * size.z;
				for (int y = 0; y < size.y; y++)
					for (int x = 0; x < width; x++)
					{
						int atlasX = placements[i].x + x;
						int atlasY = placements[i].y + y;
						if (atlasX >= 0 && atlasX < biome.AtlasSize.x && atlasY >= 0 && atlasY < biome.AtlasSize.y)
							pixels[atlasX + atlasY * biome.AtlasSize.x] = sourcePixels[x + y * width];
					}

				if (structureAsset.AllowRotation)
				{
					var rotated = biome.RotatedStructurePositions[i];
					for (int y = 0; y < size.y; y++)
						for (int x = 0; x < width; x++)
						{
							int atlasX = rotated.x + x;
							int atlasY = rotated.y + y;
							if (atlasX >= 0 && atlasX < biome.AtlasSize.x && atlasY >= 0 && atlasY < biome.AtlasSize.y)
								pixels[atlasX + atlasY * biome.AtlasSize.x] = cached.rotatedPixels[x + y * width];
						}
				}
			}
			preview.SetPixels32(pixels);
			preview.Apply(false, false);
			return true;
		}

		private bool BuildStructurePreviewCache(MineStructure structureAsset, Dictionary<BlockTexture, byte> blockIds, out CachedStructurePreview cached)
		{
			cached = null;
				bool rotationOnly = structureAsset.RotationOnly;
				var structure = new SerializedObject(structureAsset);
				var size = structure.FindProperty("size").vector3IntValue;
				var positions = structure.FindProperty("positions");
				var sizes = structure.FindProperty("sizes");
				var red = structure.FindProperty("red");
				var green = structure.FindProperty("green");
				var blue = structure.FindProperty("blue");
				var settings = structure.FindProperty("settings");
				var layers = structure.FindProperty("layers");
				int width = size.x * size.z;
				var localPixels = new Color32[width * size.y];
			var rotatedPixels = new Color32[width * size.y];
				for (int layer = 0; layer < layers.arraySize; layer++)
				{
					var range = layers.GetArrayElementAtIndex(layer).vector2IntValue;
					for (int zone = range.x; zone < range.y; zone++)
					{
						var position = positions.GetArrayElementAtIndex(zone).vector2IntValue;
						var zoneSize = sizes.GetArrayElementAtIndex(zone).vector2IntValue;
						if (!TryGetBlockId(red, zone, blockIds, out byte r) ||
							!TryGetBlockId(green, zone, blockIds, out byte g) ||
							!TryGetBlockId(blue, zone, blockIds, out byte b))
						{
							Debug.LogError($"В зоне {zone} есть блок, которого нет в атласе.", structureAsset);
							return false;
						}
						int flags = settings.GetArrayElementAtIndex(zone).intValue;
						byte alpha = (byte)((flags & 0xBF) | ((flags >> 2) & 0x40));
						if ((flags & 0x40) == 0) b = 255;
						var pixel = new Color32(r, g, b, alpha);
						for (int y = 0; y < zoneSize.y; y++)
							for (int x = 0; x < zoneSize.x; x++)
							{
								int localX = rotationOnly
									? (position.x + x) * size.z + size.z - 1 - layer
									: position.x + layer * size.x + x;
								int localY = position.y + y;
								if (localX >= 0 && localX < width && localY >= 0 && localY < size.y)
									localPixels[localX + localY * width] = pixel;
								int rotatedX = (position.x + x) * size.z + size.z - 1 - layer;
								if (rotatedX >= 0 && rotatedX < width && localY >= 0 && localY < size.y)
									rotatedPixels[rotatedX + localY * width] = new Color32(RotateBlock(r), RotateBlock(g), RotateBlock(b), alpha);
							}
					}
				}
			cached = new CachedStructurePreview { size = size, pixels = localPixels, rotatedPixels = rotatedPixels };
			return true;
		}

		private static Color32 RotatePreviewPixel(Color32 pixel)
		{
			return new Color32(RotateBlock(pixel.r), RotateBlock(pixel.g), RotateBlock(pixel.b), pixel.a);
		}

		private static bool TryGetBlockId(SerializedProperty channel, int zone, Dictionary<BlockTexture, byte> blockIds, out byte id)
		{
			id = 0;
			if (zone < 0 || zone >= channel.arraySize) return false;
			var value = channel.GetArrayElementAtIndex(zone);
			if (value.objectReferenceValue == null) return value.objectReferenceInstanceIDValue == 0;
			if (blockIds == null)
			{
				id = 255;
				return true;
			}
			return blockIds.TryGetValue((BlockTexture)value.objectReferenceValue, out id);
		}

		private void BuildAtlas(MineStructureAtlas biome)
		{
			var folder = System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(biome)).Replace('\\', '/');
			var listedStructures = new HashSet<MineStructure>(biome.Structures);
			foreach (string guid in AssetDatabase.FindAssets("t:MineStructure", new[] { folder }))
			{
				string path = AssetDatabase.GUIDToAssetPath(guid);
				if (System.IO.Path.GetDirectoryName(path).Replace('\\', '/') != folder) continue;
				var structure = AssetDatabase.LoadAssetAtPath<MineStructure>(path);
				if (structure != null && !listedStructures.Contains(structure))
					Debug.LogWarning($"Structure '{structure.name}' is missing from atlas '{biome.name}'.", structure);
			}

			var blockAtlas = AssetDatabase.LoadAssetAtPath<MineAtlas>(
				AssetDatabase.GUIDToAssetPath(EditorPrefs.GetString("MineStructureEditorAtlas")));
			if (blockAtlas == null)
			{
				Debug.LogError("Выбери атлас блоков в редакторе структуры.", biome);
				return;
			}
			var blockIds = new Dictionary<BlockTexture, byte>();
			var blocks = blockAtlas.Blocks;
			for (int id = 1; id < blocks.Length && id <= byte.MaxValue; id++)
				if (blocks[id] != null && !blockIds.ContainsKey(blocks[id]))
					blockIds.Add(blocks[id], (byte)id);
			previewEntries = null;
			if (!RebuildPreview(biome, blockIds)) return;
			var atlasFolder = folder + "/BiomeAtlases";
			if (!AssetDatabase.IsValidFolder(atlasFolder))
				AssetDatabase.CreateFolder(folder, "BiomeAtlases");

			BuildStructureAtlas(biome, atlasFolder);
			AssetDatabase.SaveAssets();
			AssetDatabase.Refresh();
		}

		private void BuildStructureAtlas(MineStructureAtlas biome, string atlasFolder)
		{
			int metadataRows = biome.BiomeNames.Length;
			int atlasWidth = biome.AtlasSize.x;
			if (biome.Structures.Length > 128)
			{
				Debug.LogError("Structure distribution supports up to 128 atlas entries.", biome);
				return;
			}
			int distributionStart = biome.AtlasSize.y + metadataRows;
			int atlasHeight = distributionStart + metadataRows + 1;
			var path = atlasFolder + "/" + biome.name + ".asset";
			var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
			bool recreateAtlas = atlas == null ||
				atlas.width != atlasWidth ||
				atlas.height != atlasHeight ||
				atlas.isDataSRGB;

			if (recreateAtlas)
			{
				var replacement = new Texture2D(
					atlasWidth,
					atlasHeight,
					TextureFormat.RGBA32,
					false,
					true);
				replacement.name = biome.name;
				replacement.filterMode = FilterMode.Point;
				replacement.wrapMode = TextureWrapMode.Clamp;

				if (atlas != null)
				{
					EditorUtility.CopySerialized(replacement, atlas);
					DestroyImmediate(replacement);
					EditorUtility.SetDirty(atlas);
				}
				else
				{
					atlas = replacement;
					AssetDatabase.CreateAsset(atlas, path);
				}
			}

			atlas.name = biome.name;
			atlas.filterMode = FilterMode.Point;
			atlas.wrapMode = TextureWrapMode.Clamp;

			var atlasPixels = new Color32[atlasWidth * atlasHeight];
			atlasPixels[(atlasHeight - 1) * atlasWidth] = new Color32(77, 83, 5, (byte)metadataRows);
			var previewPixels = preview.GetPixels32();
			for (int y = 0; y < biome.AtlasSize.y; y++)
				Array.Copy(
					previewPixels,
					y * atlasWidth,
					atlasPixels,
					(y + metadataRows) * atlasWidth,
					atlasWidth);

			for (int biomeIndex = 0; biomeIndex < metadataRows; biomeIndex++)
			{
				int metadataX = 0;
				for (int structureIndex = 0;
					structureIndex < biome.Structures.Length && metadataX < atlasWidth;
					structureIndex++)
				{
					var structure = biome.Structures[structureIndex];
					if (structure == null) continue;

					int probabilityIndex = biomeIndex * biome.Structures.Length + structureIndex;
					int probability = probabilityIndex < biome.BiomeProbabilities.Length
						? Mathf.Clamp(biome.BiomeProbabilities[probabilityIndex], 0, atlasWidth)
						: 0;
					int rotatedProbability = structure.AllowRotation && probabilityIndex < biome.RotatedBiomeProbabilities.Length
						? Mathf.Clamp(biome.RotatedBiomeProbabilities[probabilityIndex], 0, atlasWidth)
						: 0;
					if (probability == 0 && rotatedProbability == 0) continue;

					var structureData = new SerializedObject(structure);
					var noiseIndex = structureData.FindProperty("noiseIndex");
					if (noiseIndex.intValue != structureIndex)
					{
						noiseIndex.intValue = structureIndex;
						structureData.ApplyModifiedPropertiesWithoutUndo();
					}
					var structureSize = structureData.FindProperty("size").vector3IntValue;
					int variableHeight = structureData.FindProperty("variableHeight").intValue & 7;
					var structurePosition = biome.StructurePositions[structureIndex];

					byte packedHeight = (byte)(
						((structureSize.y - 3) & 31) |
						(variableHeight << 5));
					var metadata = structure.PackAtlasMetadata(
						(byte)structurePosition.x,
						(byte)(structurePosition.y + metadataRows), structure.RotationOnly);
					Color32 distribution = structure.PackAtlasDistribution(packedHeight);

					int writeCount = Mathf.Min(probability + rotatedProbability, atlasWidth - metadataX);
					var rotatedMetadata = metadata;
					if (structure.AllowRotation)
					{
						var rotated = biome.RotatedStructurePositions[structureIndex];
						rotatedMetadata = structure.PackAtlasMetadata(
							(byte)rotated.x, (byte)(rotated.y + metadataRows), true);
					}
					for (int copy = 0; copy < writeCount; copy++, metadataX++)
					{
						atlasPixels[biomeIndex * atlasWidth + metadataX] = copy < probability ? metadata : rotatedMetadata;
						atlasPixels[(distributionStart + biomeIndex) * atlasWidth + metadataX] = distribution;
					}
				}
			}

			atlas.SetPixels32(atlasPixels);
			atlas.Apply(false, false);
			EditorUtility.SetDirty(atlas);
			BuildUnsignedAtlas(atlas, atlasFolder);
		}

		private static void BuildUnsignedAtlas(Texture2D atlas, string atlasFolder)
		{
			var shader = Shader.Find("VRC_MINE/Gen/InitializeStructureAtlas");
			if (shader == null)
			{
				Debug.LogError("Не найден шейдер инициализации структурного атласа.", atlas);
				return;
			}

			string name = atlas.name + "U";
			string materialPath = atlasFolder + "/" + name + "Init.mat";
			var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
			if (material == null)
			{
				material = new Material(shader);
				AssetDatabase.CreateAsset(material, materialPath);
			}
			material.shader = shader;
			material.SetTexture("_Source", atlas);
			EditorUtility.SetDirty(material);

			string texturePath = atlasFolder + "/" + name + ".asset";
			var texture = AssetDatabase.LoadAssetAtPath<CustomRenderTexture>(texturePath);
			bool createAsset = texture == null;
			if (createAsset)
				texture = new CustomRenderTexture(atlas.width, atlas.height, RenderTextureFormat.ARGB32);
			else
				texture.Release();

			texture.name = name;
			texture.width = atlas.width;
			texture.height = atlas.height;
			texture.graphicsFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UInt;
			texture.filterMode = FilterMode.Point;
			texture.wrapMode = TextureWrapMode.Clamp;
			texture.useMipMap = false;
			texture.autoGenerateMips = false;
			texture.initializationSource = CustomRenderTextureInitializationSource.Material;
			texture.initializationMaterial = material;
			texture.initializationMode = CustomRenderTextureUpdateMode.OnLoad;
			texture.updateMode = CustomRenderTextureUpdateMode.OnDemand;
			if (createAsset) AssetDatabase.CreateAsset(texture, texturePath);
			EditorUtility.SetDirty(texture);
		}

		private void OnDisable()
		{
			if (preview != null) DestroyImmediate(preview);
			if (checkerTexture != null) DestroyImmediate(checkerTexture);
		}
	}

}

