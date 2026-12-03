using UnityEngine;

namespace VRC_MINE.Tools
{
	[CreateAssetMenu(fileName = "MineStructure", menuName = "MineTools/Structures/MineStructure")]
	public class MineStructure : ScriptableObject
	{
		#region base
		[SerializeField] private Vector3Int size = new Vector3Int(3, 3, 3);
		[SerializeField] private Vector3Int root = new Vector3Int(1, 0, 1);
		[SerializeField] private int variableHeight;
		[SerializeField, Range(0f, 1f)] private float noiseMin;
		[SerializeField, Range(0f, 1f)] private float noiseMax = 1f;
		[SerializeField, Range(0f, 1f)] private float noiseScale;
		[SerializeField] private bool allowMirroring = true;
		[SerializeField] private bool allowRotation;
		[SerializeField] private bool rotationOnly;
		internal bool RotationOnly => rotationOnly;
		internal bool AllowRotation => allowRotation && !rotationOnly;
		[SerializeField] private bool allowShallowWater;
		[SerializeField] private bool allowDeepWater;
		[SerializeField] private bool plantRootTwoBlocksDeep;
		[SerializeField, Range(1, 6)] private int extentPositiveX = 1;
		[SerializeField, Range(1, 6)] private int extentNegativeX = 1;
		[SerializeField, Range(1, 6)] private int extentPositiveZ = 1;
		[SerializeField, Range(1, 6)] private int extentNegativeZ = 1;
		[SerializeField, HideInInspector] private int noiseIndex;

		internal Color32 PackDistribution(int index)
		{
			int lower = Mathf.RoundToInt(Mathf.Min(noiseMin, noiseMax) * 15f);
			int upper = Mathf.RoundToInt(Mathf.Max(noiseMin, noiseMax) * 15f);
			return new Color32(
				(byte)(lower | (upper << 4)),
				0,
				(byte)Mathf.RoundToInt(noiseScale * 255f),
				(byte)((index & 127) | (allowMirroring ? 128 : 0)));
		}

		internal Color32 PreviewDistribution => PackDistribution(noiseIndex);

		internal byte PackGenerationFlags()
		{
			int flags = 0;
			if (allowShallowWater) flags |= 1;
			if (allowDeepWater) flags |= 1 << 1;
			if (plantRootTwoBlocksDeep) flags |= 1 << 2;
			return (byte)flags;
		}

		internal Color32 PackAtlasDistribution(byte packedHeight)
		{
			var distribution = PackDistribution(noiseIndex);
			return new Color32(
				distribution.r,
				distribution.b,
				PackGenerationFlags(),
				packedHeight);
		}

		internal Color32 PackAtlasMetadata(byte x, byte y, bool rotated)
		{
			return new Color32(x, y,
				(byte)((rotated ? PackExtents(extentNegativeZ, extentPositiveZ)
					: PackExtents(extentPositiveX, extentNegativeX)) |
					(allowMirroring ? 64 : 0) | ((variableHeight & 8) << 4)),
				rotated ? PackExtents(extentPositiveX, extentNegativeX)
					: PackExtents(extentPositiveZ, extentNegativeZ));
		}

		private static byte PackExtents(int positive, int negative)
		{
			int low = Mathf.Clamp(positive, 1, 8) - 1;
			int high = Mathf.Clamp(negative, 1, 8) - 1;
			return (byte)(low | (high << 3));
		}
		#endregion

		#region main
		[SerializeField] private Vector2Int[] positions = new Vector2Int[0];
		[SerializeField] private Vector2Int[] sizes = new Vector2Int[0];
		[SerializeField] private BlockTexture[] red = new BlockTexture[0];
		[SerializeField] private BlockTexture[] green = new BlockTexture[0];
		[SerializeField] private BlockTexture[] blue = new BlockTexture[0];
		[SerializeField] private int[] settings = new int[0];
		[SerializeField] private Vector2Int[] layers = new Vector2Int[3];
		#endregion

		[SerializeField] public BlockTexture[] blockPalette = new BlockTexture[0];

		private void OnValidate()
		{
			variableHeight = Mathf.Clamp(variableHeight, 0, 15);
		}


		public void UpdateProperties(
			Vector2Int[] positions,
			Vector2Int[] sizes,
			BlockTexture[] red,
			BlockTexture[] green,
			BlockTexture[] blue,
			int[] settings,
			Vector2Int[] layers)
		{
			this.positions = positions;
			this.sizes = sizes;
			this.red = red;
			this.green = green;
			this.blue = blue;
			this.settings = settings;
			this.layers = layers;
		}
	}

}
