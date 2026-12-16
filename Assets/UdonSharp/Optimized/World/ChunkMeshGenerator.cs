using UdonSharp;
using UnityEngine;
#if UNITY_EDITOR && !COMPILER_UDONSHARP
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
#endif

namespace VRC_MINE.World
{
	[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
	public class ChunkMeshGenerator : UdonSharpBehaviour
	{
		// Baked chunk meshes (context menu "Bake Chunk Meshes"), indexed by ChunkMeshType. One UInt32 per vertex, see Optimization/WorldVertexDecode.cginc.
		[SerializeField] private Mesh[] meshes = new Mesh[9];

		public Mesh GetMesh(ChunkMeshType type)
		{
			if (type == ChunkMeshType.NN) return null;
			return meshes[(int)type];
		}
		public void Generate()
		{
			// Nothing is generated at runtime: the meshes are baked in the editor.
			if (meshes[0] == null) Debug.LogError("ChunkMeshGenerator: chunk meshes are not baked (context menu: Bake Chunk Meshes).");
		}

#if UNITY_EDITOR && !COMPILER_UDONSHARP
		private Mesh CreateTypePP()
		{
			var m = new Mesh();
			var q = 385;
			var v = new Vector3[q * 4];
			var c = new Color[q * 4];
			var uv = new Vector2[q * 4];
			var t = new int[q * 6];
			var id = 0;
			for (var i = 0; i < 32; i++)
			{
				for (var j = 0; j < 4; j++)
				{
					var y = j * 32;
					var id4 = id * 4;
					var uvC = new Vector2(i, j);

					v[id4] = new Vector3(i, y, 0);
					c[id4] = new Color(1, 0, 0, 0);
					uv[id4++] = uvC;

					v[id4] = new Vector3(i, y + 32, 0);
					c[id4] = new Color(1, 0, 0, 0.25f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(i, y + 32, 32);
					c[id4] = new Color(1, 0, 0, 0.75f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(i, y, 32);
					c[id4] = new Color(1, 0, 0, 1);
					uv[id4] = uvC;

					id4 -= 3;
					var id6 = id * 6;

					t[id6++] = id4;
					t[id6++] = id4 + 1;
					t[id6++] = id4 + 2;

					t[id6++] = id4;
					t[id6++] = id4 + 2;
					t[id6] = id4 + 3;
					id++;
				}
			}
			for (var i = 0; i < 32; i++)
			{
				for (var j = 0; j < 4; j++)
				{
					var uvC = new Vector2(i, j + 4);
					var y = j * 32;
					var id4 = id * 4;

					v[id4] = new Vector3(0, y, i);
					c[id4] = new Color(0, 0, 1, 0);
					uv[id4++] = uvC;

					v[id4] = new Vector3(0, y + 32, i);
					c[id4] = new Color(0, 0, 1, 0.25f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(32, y + 32, i);
					c[id4] = new Color(0, 0, 1, 0.75f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(32, y, i);
					c[id4] = new Color(0, 0, 1, 1);
					uv[id4] = uvC;

					id4 -= 3;
					var id6 = id * 6;

					t[id6++] = id4;
					t[id6++] = id4 + 1;
					t[id6++] = id4 + 2;

					t[id6++] = id4;
					t[id6++] = id4 + 2;
					t[id6] = id4 + 3;
					id++;
				}
			}
			for (var i = 128; i > -1; i--)
			{
				var uvC = new Vector2((i - 1) & 31, ((i - 1) >> 5) + 8);
				var id4 = id * 4;
				v[id4] = new Vector3(0, i, 0);
				c[id4] = new Color(0, 1, 0, 0);
				uv[id4++] = uvC;

				v[id4] = new Vector3(0, i, 32);
				c[id4] = new Color(0, 1, 0, 0.25f);
				uv[id4++] = uvC;

				v[id4] = new Vector3(32, i, 32);
				c[id4] = new Color(0, 1, 0, 0.75f);
				uv[id4++] = uvC;

				v[id4] = new Vector3(32, i, 0);
				c[id4] = new Color(0, 1, 0, 1);
				uv[id4] = uvC;

				id4 -= 3;
				var id6 = id * 6;

				t[id6++] = id4;
				t[id6++] = id4 + 1;
				t[id6++] = id4 + 2;

				t[id6++] = id4;
				t[id6++] = id4 + 2;
				t[id6] = id4 + 3;
				id++;
			}

			m.vertices = v;
			m.uv = uv;
			m.colors = c;
			m.triangles = t;

			return m;
		}

		private Mesh CreateTypeMP()
		{
			var m = new Mesh();
			var q = 385;
			var v = new Vector3[q * 4];
			var c = new Color[q * 4];
			var uv = new Vector2[q * 4];
			var t = new int[q * 6];
			var id = 0;
			for (var i = 31; i > -1; i--)
			{
				for (var j = 0; j < 4; j++)
				{
					var y = j * 32;
					var id4 = id * 4;
					var uvC = new Vector2(i, j);

					v[id4] = new Vector3(i, y, 0);
					c[id4] = new Color(1, 0, 0, 0);
					uv[id4++] = uvC;

					v[id4] = new Vector3(i, y + 32, 0);
					c[id4] = new Color(1, 0, 0, 0.25f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(i, y + 32, 32);
					c[id4] = new Color(1, 0, 0, 0.75f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(i, y, 32);
					c[id4] = new Color(1, 0, 0, 1);
					uv[id4] = uvC;

					id4 -= 3;
					var id6 = id * 6;

					t[id6++] = id4;
					t[id6++] = id4 + 1;
					t[id6++] = id4 + 2;

					t[id6++] = id4;
					t[id6++] = id4 + 2;
					t[id6] = id4 + 3;
					id++;
				}
			}
			for (var i = 0; i < 32; i++)
			{
				for (var j = 0; j < 4; j++)
				{
					var uvC = new Vector2(i, j + 4);
					var y = j * 32;
					var id4 = id * 4;

					v[id4] = new Vector3(0, y, i);
					c[id4] = new Color(0, 0, 1, 0);
					uv[id4++] = uvC;

					v[id4] = new Vector3(0, y + 32, i);
					c[id4] = new Color(0, 0, 1, 0.25f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(32, y + 32, i);
					c[id4] = new Color(0, 0, 1, 0.75f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(32, y, i);
					c[id4] = new Color(0, 0, 1, 1);
					uv[id4] = uvC;

					id4 -= 3;
					var id6 = id * 6;

					t[id6++] = id4;
					t[id6++] = id4 + 1;
					t[id6++] = id4 + 2;

					t[id6++] = id4;
					t[id6++] = id4 + 2;
					t[id6] = id4 + 3;
					id++;
				}
			}
			for (var i = 128; i > -1; i--)
			{
				var uvC = new Vector2((i - 1) & 31, ((i - 1) >> 5) + 8);
				var id4 = id * 4;
				v[id4] = new Vector3(0, i, 0);
				c[id4] = new Color(0, 1, 0, 0);
				uv[id4++] = uvC;

				v[id4] = new Vector3(0, i, 32);
				c[id4] = new Color(0, 1, 0, 0.25f);
				uv[id4++] = uvC;

				v[id4] = new Vector3(32, i, 32);
				c[id4] = new Color(0, 1, 0, 0.75f);
				uv[id4++] = uvC;

				v[id4] = new Vector3(32, i, 0);
				c[id4] = new Color(0, 1, 0, 1);
				uv[id4] = uvC;

				id4 -= 3;
				var id6 = id * 6;

				t[id6++] = id4;
				t[id6++] = id4 + 1;
				t[id6++] = id4 + 2;

				t[id6++] = id4;
				t[id6++] = id4 + 2;
				t[id6] = id4 + 3;
				id++;
			}

			m.vertices = v;
			m.uv = uv;
			m.colors = c;
			m.triangles = t;

			return m;
		}

		private Mesh CreateTypePM()
		{
			var m = new Mesh();
			var q = 385;
			var v = new Vector3[q * 4];
			var c = new Color[q * 4];
			var uv = new Vector2[q * 4];
			var t = new int[q * 6];
			var id = 0;
			for (var i = 0; i < 32; i++)
			{
				for (var j = 0; j < 4; j++)
				{
					var y = j * 32;
					var id4 = id * 4;
					var uvC = new Vector2(i, j);

					v[id4] = new Vector3(i, y, 0);
					c[id4] = new Color(1, 0, 0, 0);
					uv[id4++] = uvC;

					v[id4] = new Vector3(i, y + 32, 0);
					c[id4] = new Color(1, 0, 0, 0.25f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(i, y + 32, 32);
					c[id4] = new Color(1, 0, 0, 0.75f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(i, y, 32);
					c[id4] = new Color(1, 0, 0, 1);
					uv[id4] = uvC;

					id4 -= 3;
					var id6 = id * 6;

					t[id6++] = id4;
					t[id6++] = id4 + 1;
					t[id6++] = id4 + 2;

					t[id6++] = id4;
					t[id6++] = id4 + 2;
					t[id6] = id4 + 3;
					id++;
				}
			}
			for (var i = 31; i > -1; i--)
			{
				for (var j = 0; j < 4; j++)
				{
					var uvC = new Vector2(i, j + 4);
					var y = j * 32;
					var id4 = id * 4;

					v[id4] = new Vector3(0, y, i);
					c[id4] = new Color(0, 0, 1, 0);
					uv[id4++] = uvC;

					v[id4] = new Vector3(0, y + 32, i);
					c[id4] = new Color(0, 0, 1, 0.25f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(32, y + 32, i);
					c[id4] = new Color(0, 0, 1, 0.75f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(32, y, i);
					c[id4] = new Color(0, 0, 1, 1);
					uv[id4] = uvC;

					id4 -= 3;
					var id6 = id * 6;

					t[id6++] = id4;
					t[id6++] = id4 + 1;
					t[id6++] = id4 + 2;

					t[id6++] = id4;
					t[id6++] = id4 + 2;
					t[id6] = id4 + 3;
					id++;
				}
			}
			for (var i = 128; i > -1; i--)
			{
				var uvC = new Vector2((i - 1) & 31, ((i - 1) >> 5) + 8);
				var id4 = id * 4;
				v[id4] = new Vector3(0, i, 0);
				c[id4] = new Color(0, 1, 0, 0);
				uv[id4++] = uvC;

				v[id4] = new Vector3(0, i, 32);
				c[id4] = new Color(0, 1, 0, 0.25f);
				uv[id4++] = uvC;

				v[id4] = new Vector3(32, i, 32);
				c[id4] = new Color(0, 1, 0, 0.75f);
				uv[id4++] = uvC;

				v[id4] = new Vector3(32, i, 0);
				c[id4] = new Color(0, 1, 0, 1);
				uv[id4] = uvC;

				id4 -= 3;
				var id6 = id * 6;

				t[id6++] = id4;
				t[id6++] = id4 + 1;
				t[id6++] = id4 + 2;

				t[id6++] = id4;
				t[id6++] = id4 + 2;
				t[id6] = id4 + 3;
				id++;
			}

			m.vertices = v;
			m.uv = uv;
			m.colors = c;
			m.triangles = t;

			return m;
		}

		private Mesh CreateTypeMM()
		{
			var m = new Mesh();
			var q = 385;
			var v = new Vector3[q * 4];
			var c = new Color[q * 4];
			var uv = new Vector2[q * 4];
			var t = new int[q * 6];
			var id = 0;
			for (var i = 31; i > -1; i--)
			{
				for (var j = 0; j < 4; j++)
				{
					var y = j * 32;
					var id4 = id * 4;
					var uvC = new Vector2(i, j);

					v[id4] = new Vector3(i, y, 0);
					c[id4] = new Color(1, 0, 0, 0);
					uv[id4++] = uvC;

					v[id4] = new Vector3(i, y + 32, 0);
					c[id4] = new Color(1, 0, 0, 0.25f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(i, y + 32, 32);
					c[id4] = new Color(1, 0, 0, 0.75f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(i, y, 32);
					c[id4] = new Color(1, 0, 0, 1);
					uv[id4] = uvC;

					id4 -= 3;
					var id6 = id * 6;

					t[id6++] = id4;
					t[id6++] = id4 + 1;
					t[id6++] = id4 + 2;

					t[id6++] = id4;
					t[id6++] = id4 + 2;
					t[id6] = id4 + 3;
					id++;
				}
			}
			for (var i = 31; i > -1; i--)
			{
				for (var j = 0; j < 4; j++)
				{
					var uvC = new Vector2(i, j + 4);
					var y = j * 32;
					var id4 = id * 4;

					v[id4] = new Vector3(0, y, i);
					c[id4] = new Color(0, 0, 1, 0);
					uv[id4++] = uvC;

					v[id4] = new Vector3(0, y + 32, i);
					c[id4] = new Color(0, 0, 1, 0.25f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(32, y + 32, i);
					c[id4] = new Color(0, 0, 1, 0.75f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(32, y, i);
					c[id4] = new Color(0, 0, 1, 1);
					uv[id4] = uvC;

					id4 -= 3;
					var id6 = id * 6;

					t[id6++] = id4;
					t[id6++] = id4 + 1;
					t[id6++] = id4 + 2;

					t[id6++] = id4;
					t[id6++] = id4 + 2;
					t[id6] = id4 + 3;
					id++;
				}
			}
			for (var i = 128; i > -1; i--)
			{
				var uvC = new Vector2((i - 1) & 31, ((i - 1) >> 5) + 8);
				var id4 = id * 4;
				v[id4] = new Vector3(0, i, 0);
				c[id4] = new Color(0, 1, 0, 0);
				uv[id4++] = uvC;

				v[id4] = new Vector3(0, i, 32);
				c[id4] = new Color(0, 1, 0, 0.25f);
				uv[id4++] = uvC;

				v[id4] = new Vector3(32, i, 32);
				c[id4] = new Color(0, 1, 0, 0.75f);
				uv[id4++] = uvC;

				v[id4] = new Vector3(32, i, 0);
				c[id4] = new Color(0, 1, 0, 1);
				uv[id4] = uvC;

				id4 -= 3;
				var id6 = id * 6;

				t[id6++] = id4;
				t[id6++] = id4 + 1;
				t[id6++] = id4 + 2;

				t[id6++] = id4;
				t[id6++] = id4 + 2;
				t[id6] = id4 + 3;
				id++;
			}

			m.vertices = v;
			m.uv = uv;
			m.colors = c;
			m.triangles = t;

			return m;
		}

		private Mesh CreateTypeEP()
		{
			var m = new Mesh();
			var q = 381;
			var v = new Vector3[q * 4];
			var c = new Color[q * 4];
			var uv = new Vector2[q * 4];
			var t = new int[q * 6];
			var id = 0;
			for (var i = 31; i > 0; i--)
			{
				for (var j = 0; j < 4; j++)
				{
					var y = j * 32;
					var id4 = id * 4;
					var uvC = new Vector2(i, j);

					v[id4] = new Vector3(i, y, 0);
					c[id4] = new Color(1, 0, 0, 0);
					uv[id4++] = uvC;

					v[id4] = new Vector3(i, y + 32, 0);
					c[id4] = new Color(1, 0, 0, 0.25f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(i, y + 32, 32);
					c[id4] = new Color(1, 0, 0, 0.75f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(i, y, 32);
					c[id4] = new Color(1, 0, 0, 1);
					uv[id4] = uvC;

					id4 -= 3;
					var id6 = id * 6;

					t[id6++] = id4;
					t[id6++] = id4 + 1;
					t[id6++] = id4 + 2;

					t[id6++] = id4;
					t[id6++] = id4 + 2;
					t[id6] = id4 + 3;
					id++;
				}
			}
			for (var i = 0; i < 32; i++)
			{
				for (var j = 0; j < 4; j++)
				{
					var uvC = new Vector2(i, j + 4);
					var y = j * 32;
					var id4 = id * 4;

					v[id4] = new Vector3(0, y, i);
					c[id4] = new Color(0, 0, 1, 0);
					uv[id4++] = uvC;

					v[id4] = new Vector3(0, y + 32, i);
					c[id4] = new Color(0, 0, 1, 0.25f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(32, y + 32, i);
					c[id4] = new Color(0, 0, 1, 0.75f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(32, y, i);
					c[id4] = new Color(0, 0, 1, 1);
					uv[id4] = uvC;

					id4 -= 3;
					var id6 = id * 6;

					t[id6++] = id4;
					t[id6++] = id4 + 1;
					t[id6++] = id4 + 2;

					t[id6++] = id4;
					t[id6++] = id4 + 2;
					t[id6] = id4 + 3;
					id++;
				}
			}
			for (var i = 128; i > -1; i--)
			{
				var uvC = new Vector2((i - 1) & 31, ((i - 1) >> 5) + 8);
				var id4 = id * 4;
				v[id4] = new Vector3(0, i, 0);
				c[id4] = new Color(0, 1, 0, 0);
				uv[id4++] = uvC;

				v[id4] = new Vector3(0, i, 32);
				c[id4] = new Color(0, 1, 0, 0.25f);
				uv[id4++] = uvC;

				v[id4] = new Vector3(32, i, 32);
				c[id4] = new Color(0, 1, 0, 0.75f);
				uv[id4++] = uvC;

				v[id4] = new Vector3(32, i, 0);
				c[id4] = new Color(0, 1, 0, 1);
				uv[id4] = uvC;

				id4 -= 3;
				var id6 = id * 6;

				t[id6++] = id4;
				t[id6++] = id4 + 1;
				t[id6++] = id4 + 2;

				t[id6++] = id4;
				t[id6++] = id4 + 2;
				t[id6] = id4 + 3;
				id++;
			}

			m.vertices = v;
			m.uv = uv;
			m.colors = c;
			m.triangles = t;

			return m;
		}

		private Mesh CreateTypePE()
		{
			var m = new Mesh();
			var q = 381;
			var v = new Vector3[q * 4];
			var c = new Color[q * 4];
			var uv = new Vector2[q * 4];
			var t = new int[q * 6];
			var id = 0;
			for (var i = 0; i < 32; i++)
			{
				for (var j = 0; j < 4; j++)
				{
					var y = j * 32;
					var id4 = id * 4;
					var uvC = new Vector2(i, j);

					v[id4] = new Vector3(i, y, 0);
					c[id4] = new Color(1, 0, 0, 0);
					uv[id4++] = uvC;

					v[id4] = new Vector3(i, y + 32, 0);
					c[id4] = new Color(1, 0, 0, 0.25f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(i, y + 32, 32);
					c[id4] = new Color(1, 0, 0, 0.75f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(i, y, 32);
					c[id4] = new Color(1, 0, 0, 1);
					uv[id4] = uvC;

					id4 -= 3;
					var id6 = id * 6;

					t[id6++] = id4;
					t[id6++] = id4 + 1;
					t[id6++] = id4 + 2;

					t[id6++] = id4;
					t[id6++] = id4 + 2;
					t[id6] = id4 + 3;
					id++;
				}
			}
			for (var i = 31; i > 0; i--)
			{
				for (var j = 0; j < 4; j++)
				{
					var uvC = new Vector2(i, j + 4);
					var y = j * 32;
					var id4 = id * 4;

					v[id4] = new Vector3(0, y, i);
					c[id4] = new Color(0, 0, 1, 0);
					uv[id4++] = uvC;

					v[id4] = new Vector3(0, y + 32, i);
					c[id4] = new Color(0, 0, 1, 0.25f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(32, y + 32, i);
					c[id4] = new Color(0, 0, 1, 0.75f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(32, y, i);
					c[id4] = new Color(0, 0, 1, 1);
					uv[id4] = uvC;

					id4 -= 3;
					var id6 = id * 6;

					t[id6++] = id4;
					t[id6++] = id4 + 1;
					t[id6++] = id4 + 2;

					t[id6++] = id4;
					t[id6++] = id4 + 2;
					t[id6] = id4 + 3;
					id++;
				}
			}
			for (var i = 128; i > -1; i--)
			{
				var uvC = new Vector2((i - 1) & 31, ((i - 1) >> 5) + 8);
				var id4 = id * 4;
				v[id4] = new Vector3(0, i, 0);
				c[id4] = new Color(0, 1, 0, 0);
				uv[id4++] = uvC;

				v[id4] = new Vector3(0, i, 32);
				c[id4] = new Color(0, 1, 0, 0.25f);
				uv[id4++] = uvC;

				v[id4] = new Vector3(32, i, 32);
				c[id4] = new Color(0, 1, 0, 0.75f);
				uv[id4++] = uvC;

				v[id4] = new Vector3(32, i, 0);
				c[id4] = new Color(0, 1, 0, 1);
				uv[id4] = uvC;

				id4 -= 3;
				var id6 = id * 6;

				t[id6++] = id4;
				t[id6++] = id4 + 1;
				t[id6++] = id4 + 2;

				t[id6++] = id4;
				t[id6++] = id4 + 2;
				t[id6] = id4 + 3;
				id++;
			}

			m.vertices = v;
			m.uv = uv;
			m.colors = c;
			m.triangles = t;

			return m;
		}

		private Mesh CreateTypeEM()
		{
			var m = new Mesh();
			var q = 381;
			var v = new Vector3[q * 4];
			var c = new Color[q * 4];
			var uv = new Vector2[q * 4];
			var t = new int[q * 6];
			var id = 0;
			for (var i = 31; i > 0; i--)
			{
				for (var j = 0; j < 4; j++)
				{
					var y = j * 32;
					var id4 = id * 4;
					var uvC = new Vector2(i, j);

					v[id4] = new Vector3(i, y, 0);
					c[id4] = new Color(1, 0, 0, 0);
					uv[id4++] = uvC;

					v[id4] = new Vector3(i, y + 32, 0);
					c[id4] = new Color(1, 0, 0, 0.25f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(i, y + 32, 32);
					c[id4] = new Color(1, 0, 0, 0.75f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(i, y, 32);
					c[id4] = new Color(1, 0, 0, 1);
					uv[id4] = uvC;

					id4 -= 3;
					var id6 = id * 6;

					t[id6++] = id4;
					t[id6++] = id4 + 1;
					t[id6++] = id4 + 2;

					t[id6++] = id4;
					t[id6++] = id4 + 2;
					t[id6] = id4 + 3;
					id++;
				}
			}
			for (var i = 31; i > -1; i--)
			{
				for (var j = 0; j < 4; j++)
				{
					var uvC = new Vector2(i, j + 4);
					var y = j * 32;
					var id4 = id * 4;

					v[id4] = new Vector3(0, y, i);
					c[id4] = new Color(0, 0, 1, 0);
					uv[id4++] = uvC;

					v[id4] = new Vector3(0, y + 32, i);
					c[id4] = new Color(0, 0, 1, 0.25f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(32, y + 32, i);
					c[id4] = new Color(0, 0, 1, 0.75f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(32, y, i);
					c[id4] = new Color(0, 0, 1, 1);
					uv[id4] = uvC;

					id4 -= 3;
					var id6 = id * 6;

					t[id6++] = id4;
					t[id6++] = id4 + 1;
					t[id6++] = id4 + 2;

					t[id6++] = id4;
					t[id6++] = id4 + 2;
					t[id6] = id4 + 3;
					id++;
				}
			}
			for (var i = 128; i > -1; i--)
			{
				var uvC = new Vector2((i - 1) & 31, ((i - 1) >> 5) + 8);
				var id4 = id * 4;
				v[id4] = new Vector3(0, i, 0);
				c[id4] = new Color(0, 1, 0, 0);
				uv[id4++] = uvC;

				v[id4] = new Vector3(0, i, 32);
				c[id4] = new Color(0, 1, 0, 0.25f);
				uv[id4++] = uvC;

				v[id4] = new Vector3(32, i, 32);
				c[id4] = new Color(0, 1, 0, 0.75f);
				uv[id4++] = uvC;

				v[id4] = new Vector3(32, i, 0);
				c[id4] = new Color(0, 1, 0, 1);
				uv[id4] = uvC;

				id4 -= 3;
				var id6 = id * 6;

				t[id6++] = id4;
				t[id6++] = id4 + 1;
				t[id6++] = id4 + 2;

				t[id6++] = id4;
				t[id6++] = id4 + 2;
				t[id6] = id4 + 3;
				id++;
			}

			m.vertices = v;
			m.uv = uv;
			m.colors = c;
			m.triangles = t;

			return m;
		}

		private Mesh CreateTypeME()
		{
			var m = new Mesh();
			var q = 381;
			var v = new Vector3[q * 4];
			var c = new Color[q * 4];
			var uv = new Vector2[q * 4];
			var t = new int[q * 6];
			var id = 0;
			for (var i = 31; i > -1; i--)
			{
				for (var j = 0; j < 4; j++)
				{
					var y = j * 32;
					var id4 = id * 4;
					var uvC = new Vector2(i, j);

					v[id4] = new Vector3(i, y, 0);
					c[id4] = new Color(1, 0, 0, 0);
					uv[id4++] = uvC;

					v[id4] = new Vector3(i, y + 32, 0);
					c[id4] = new Color(1, 0, 0, 0.25f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(i, y + 32, 32);
					c[id4] = new Color(1, 0, 0, 0.75f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(i, y, 32);
					c[id4] = new Color(1, 0, 0, 1);
					uv[id4] = uvC;

					id4 -= 3;
					var id6 = id * 6;

					t[id6++] = id4;
					t[id6++] = id4 + 1;
					t[id6++] = id4 + 2;

					t[id6++] = id4;
					t[id6++] = id4 + 2;
					t[id6] = id4 + 3;
					id++;
				}
			}
			for (var i = 31; i > 0; i--)
			{
				for (var j = 0; j < 4; j++)
				{
					var uvC = new Vector2(i, j + 4);
					var y = j * 32;
					var id4 = id * 4;

					v[id4] = new Vector3(0, y, i);
					c[id4] = new Color(0, 0, 1, 0);
					uv[id4++] = uvC;

					v[id4] = new Vector3(0, y + 32, i);
					c[id4] = new Color(0, 0, 1, 0.25f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(32, y + 32, i);
					c[id4] = new Color(0, 0, 1, 0.75f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(32, y, i);
					c[id4] = new Color(0, 0, 1, 1);
					uv[id4] = uvC;

					id4 -= 3;
					var id6 = id * 6;

					t[id6++] = id4;
					t[id6++] = id4 + 1;
					t[id6++] = id4 + 2;

					t[id6++] = id4;
					t[id6++] = id4 + 2;
					t[id6] = id4 + 3;
					id++;
				}
			}
			for (var i = 128; i > -1; i--)
			{
				var uvC = new Vector2((i - 1) & 31, ((i - 1) >> 5) + 8);
				var id4 = id * 4;
				v[id4] = new Vector3(0, i, 0);
				c[id4] = new Color(0, 1, 0, 0);
				uv[id4++] = uvC;

				v[id4] = new Vector3(0, i, 32);
				c[id4] = new Color(0, 1, 0, 0.25f);
				uv[id4++] = uvC;

				v[id4] = new Vector3(32, i, 32);
				c[id4] = new Color(0, 1, 0, 0.75f);
				uv[id4++] = uvC;

				v[id4] = new Vector3(32, i, 0);
				c[id4] = new Color(0, 1, 0, 1);
				uv[id4] = uvC;

				id4 -= 3;
				var id6 = id * 6;

				t[id6++] = id4;
				t[id6++] = id4 + 1;
				t[id6++] = id4 + 2;

				t[id6++] = id4;
				t[id6++] = id4 + 2;
				t[id6] = id4 + 3;
				id++;
			}

			m.vertices = v;
			m.uv = uv;
			m.colors = c;
			m.triangles = t;

			return m;
		}

		private Mesh CreateTypeEE()
		{
			var m = new Mesh();
			var q = 377;
			var v = new Vector3[q * 4];
			var c = new Color[q * 4];
			var uv = new Vector2[q * 4];
			var t = new int[q * 6];
			var id = 0;
			for (var i = 31; i > 0; i--)
			{
				for (var j = 0; j < 4; j++)
				{
					var y = j * 32;
					var id4 = id * 4;
					var uvC = new Vector2(i, j);

					v[id4] = new Vector3(i, y, 0);
					c[id4] = new Color(1, 0, 0, 0);
					uv[id4++] = uvC;

					v[id4] = new Vector3(i, y + 32, 0);
					c[id4] = new Color(1, 0, 0, 0.25f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(i, y + 32, 32);
					c[id4] = new Color(1, 0, 0, 0.75f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(i, y, 32);
					c[id4] = new Color(1, 0, 0, 1);
					uv[id4] = uvC;

					id4 -= 3;
					var id6 = id * 6;

					t[id6++] = id4;
					t[id6++] = id4 + 1;
					t[id6++] = id4 + 2;

					t[id6++] = id4;
					t[id6++] = id4 + 2;
					t[id6] = id4 + 3;
					id++;
				}
			}
			for (var i = 31; i > 0; i--)
			{
				for (var j = 0; j < 4; j++)
				{
					var uvC = new Vector2(i, j + 4);
					var y = j * 32;
					var id4 = id * 4;

					v[id4] = new Vector3(0, y, i);
					c[id4] = new Color(0, 0, 1, 0);
					uv[id4++] = uvC;

					v[id4] = new Vector3(0, y + 32, i);
					c[id4] = new Color(0, 0, 1, 0.25f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(32, y + 32, i);
					c[id4] = new Color(0, 0, 1, 0.75f);
					uv[id4++] = uvC;

					v[id4] = new Vector3(32, y, i);
					c[id4] = new Color(0, 0, 1, 1);
					uv[id4] = uvC;

					id4 -= 3;
					var id6 = id * 6;

					t[id6++] = id4;
					t[id6++] = id4 + 1;
					t[id6++] = id4 + 2;

					t[id6++] = id4;
					t[id6++] = id4 + 2;
					t[id6] = id4 + 3;
					id++;
				}
			}
			for (var i = 128; i > -1; i--)
			{
				var uvC = new Vector2((i - 1) & 31, ((i - 1) >> 5) + 8);
				var id4 = id * 4;
				v[id4] = new Vector3(0, i, 0);
				c[id4] = new Color(0, 1, 0, 0);
				uv[id4++] = uvC;

				v[id4] = new Vector3(0, i, 32);
				c[id4] = new Color(0, 1, 0, 0.25f);
				uv[id4++] = uvC;

				v[id4] = new Vector3(32, i, 32);
				c[id4] = new Color(0, 1, 0, 0.75f);
				uv[id4++] = uvC;

				v[id4] = new Vector3(32, i, 0);
				c[id4] = new Color(0, 1, 0, 1);
				uv[id4] = uvC;

				id4 -= 3;
				var id6 = id * 6;

				t[id6++] = id4;
				t[id6++] = id4 + 1;
				t[id6++] = id4 + 2;

				t[id6++] = id4;
				t[id6++] = id4 + 2;
				t[id6] = id4 + 3;
				id++;
			}

			m.vertices = v;
			m.uv = uv;
			m.colors = c;
			m.triangles = t;

			return m;
		}

		const string BakeFolder = "Assets/Meshes/Chunk";

		// Converts a mesh made by CreateTypeXX (position, color flags, uv) into one UInt32 per vertex and checks that decoding gives the old data back.
		// bits 0-1 corner, 2-3 axis (0 X, 1 Y, 2 Z), 4-11 slice, 12-13 block row (X/Z only); must match Optimization/WorldVertexDecode.cginc.
		private static Mesh PackMesh(Mesh src, string meshName)
		{
			Vector3[] pos = src.vertices;
			Color[] col = src.colors;
			Vector2[] uv = src.uv;
			int[] tri = src.triangles;
			var packed = new uint[pos.Length];
			int errors = 0;
			for (int n = 0; n < pos.Length; n++)
			{
				int axis = col[n].r > 0.5f ? 0 : col[n].g > 0.5f ? 1 : 2;
				float a = col[n].a;
				int k = a < 0.125f ? 0 : a < 0.5f ? 1 : a < 0.875f ? 2 : 3;
				int i, j = 0;
				if (axis == 0) { i = Mathf.RoundToInt(pos[n].x); j = Mathf.RoundToInt(uv[n].y); }
				else if (axis == 2) { i = Mathf.RoundToInt(pos[n].z); j = Mathf.RoundToInt(uv[n].y) - 4; }
				else i = Mathf.RoundToInt(pos[n].y);
				if (i < 0 || i > 255 || j < 0 || j > 3) { errors++; continue; }
				packed[n] = (uint)(k | (axis << 2) | (i << 4) | (j << 12));
				// decode the same way as the shader does and compare with the source vertex
				int top = (k ^ (k >> 1)) & 1, far = k >> 1;
				Vector3 p; Vector2 u;
				if (axis == 0) { p = new Vector3(i, j * 32 + top * 32, far * 32); u = new Vector2(i, j); }
				else if (axis == 2) { p = new Vector3(far * 32, j * 32 + top * 32, i); u = new Vector2(i, j + 4); }
				else { p = new Vector3(far * 32, i, top * 32); u = i == 0 ? new Vector2(31, 7) : new Vector2((i - 1) & 31, ((i - 1) >> 5) + 8); }
				if ((p - pos[n]).sqrMagnitude > 1e-6f || (u - uv[n]).sqrMagnitude > 1e-6f) errors++;
			}
			if (errors > 0) Debug.LogError("PackMesh " + meshName + ": " + errors + " vertices do not decode back to the source data");

			var m = new Mesh { name = meshName };
			m.SetVertexBufferParams(packed.Length, new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.UInt32, 1));
			m.SetVertexBufferData(packed, 0, 0, packed.Length);
			var idx = new ushort[tri.Length];
			for (int n = 0; n < idx.Length; n++) idx[n] = (ushort)tri[n];
			m.SetIndexBufferParams(idx.Length, IndexFormat.UInt16);
			m.SetIndexBufferData(idx, 0, 0, idx.Length, MeshUpdateFlags.DontRecalculateBounds);
			m.SetSubMesh(0, new SubMeshDescriptor(0, idx.Length), MeshUpdateFlags.DontRecalculateBounds);
			// The vertex shader moves the vertices, so the bounds are set by hand: one chunk is 32 x 128 x 32.
			m.bounds = new Bounds(new Vector3(16, 64, 16), new Vector3(32, 128, 32));
			return m;
		}

		[ContextMenu("Bake Chunk Meshes")]
		private void BakeChunkMeshes()
		{
			if (!AssetDatabase.IsValidFolder("Assets/Meshes")) AssetDatabase.CreateFolder("Assets", "Meshes");
			if (!AssetDatabase.IsValidFolder(BakeFolder)) AssetDatabase.CreateFolder("Assets/Meshes", "Chunk");
			string[] names = { "PP", "MP", "PM", "MM", "EP", "PE", "EM", "ME", "EE" };
			Mesh[] built =
			{
				CreateTypePP(), CreateTypeMP(), CreateTypePM(), CreateTypeMM(), CreateTypeEP(),
				CreateTypePE(), CreateTypeEM(), CreateTypeME(), CreateTypeEE()
			};
			var baked = new Mesh[9];
			for (int i = 0; i < 9; i++)
			{
				string path = BakeFolder + "/ChunkMesh_" + names[i] + ".asset";
				var unpacked = built[i];
				built[i] = PackMesh(unpacked, "ChunkMesh_" + names[i]);
				DestroyImmediate(unpacked);
				var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
				if (existing != null)
				{
					// Keep the asset (and its GUID) so scenes and prefabs that reference it stay valid.
					EditorUtility.CopySerialized(built[i], existing);
					DestroyImmediate(built[i]);
					baked[i] = existing;
				}
				else
				{
					AssetDatabase.CreateAsset(built[i], path);
					baked[i] = built[i];
				}
				EditorUtility.SetDirty(baked[i]);
			}
			// Fill every ChunkMeshGenerator in the open scenes: the scene may contain more than one, and the one that is used is not always the one that was clicked.
			foreach (var generator in FindObjectsOfType<ChunkMeshGenerator>())
			{
				Undo.RecordObject(generator, "Bake Chunk Meshes");
				generator.meshes = baked;
				// The inspector shows the proxy; the running program reads the UdonBehaviour, so the values must be copied over explicitly.
				UdonSharpEditor.UdonSharpEditorUtility.CopyProxyToUdon(generator);
				EditorUtility.SetDirty(generator);
				PrefabUtility.RecordPrefabInstancePropertyModifications(generator);
				EditorSceneManager.MarkSceneDirty(generator.gameObject.scene);
			}
			AssetDatabase.SaveAssets();
			Debug.Log("Chunk meshes baked to " + BakeFolder);
		}
#endif
	}
}