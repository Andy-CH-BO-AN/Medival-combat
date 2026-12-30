using UnityEditor;

namespace MedievalCombat.EditorTools
{
    /// <summary>
    /// Has Unity make simpler versions of a model as it is imported (Mesh LOD). They lie in the same mesh, and the camera
    /// draws the one whose difference is too small to be seen from where it is. Not for a model with an LODGroup.
    /// </summary>
    internal static class SimplerMeshes
    {
        /// <summary>So many simpler ones, each with about half the triangles of the one before.</summary>
        private const int Levels = 4;

        public static void MakeFor(string modelPath)
        {
            if (AssetImporter.GetAtPath(modelPath) is ModelImporter importer && (!importer.generateMeshLods || importer.maximumMeshLod != Levels))
            {
                importer.generateMeshLods = true;
                importer.maximumMeshLod = Levels;
                importer.SaveAndReimport();
            }
        }
    }
}
