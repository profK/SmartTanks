using UnityEngine;

namespace SmartTanks
{
    /// <summary>Builds the playfield: a floor, a border and a few interior walls that break up lines of fire.</summary>
    public static class Arena
    {
        public const float HalfWidth = 10f;
        public const float HalfHeight = 6f;
        public const float WallThickness = 0.6f;

        public static readonly Color FloorColor = new Color(0.10f, 0.14f, 0.12f);
        public static readonly Color WallColor = new Color(0.35f, 0.50f, 0.90f);

        public static Vector2 SpawnPosition(int slot) => new Vector2(slot == 0 ? -8f : 8f, 0f);
        public static float SpawnRotation(int slot) => slot == 0 ? -90f : 90f;

        public static Transform Build(Transform parent)
        {
            var root = new GameObject("Arena").transform;
            root.SetParent(parent, false);

            var floor = new GameObject("Floor");
            floor.transform.SetParent(root, false);
            floor.transform.localScale = new Vector3(HalfWidth * 2f, HalfHeight * 2f, 1f);
            var fr = floor.AddComponent<SpriteRenderer>();
            fr.sprite = SpriteFactory.Square;
            fr.color = FloorColor;
            fr.sortingOrder = -10;

            float outerW = HalfWidth * 2f + WallThickness * 2f, outerH = HalfHeight * 2f + WallThickness * 2f;
            AddWall(root, new Vector2(0f, HalfHeight + WallThickness / 2f), new Vector2(outerW, WallThickness));
            AddWall(root, new Vector2(0f, -HalfHeight - WallThickness / 2f), new Vector2(outerW, WallThickness));
            AddWall(root, new Vector2(-HalfWidth - WallThickness / 2f, 0f), new Vector2(WallThickness, outerH));
            AddWall(root, new Vector2(HalfWidth + WallThickness / 2f, 0f), new Vector2(WallThickness, outerH));

            // Interior: a centre bar and four mirrored shelves.
            AddWall(root, new Vector2(0f, 0f), new Vector2(0.6f, 4f));
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sy in new[] { -1f, 1f })
                    AddWall(root, new Vector2(4.8f * sx, 3f * sy), new Vector2(3f, 0.6f));
            return root;
        }

        private static void AddWall(Transform parent, Vector2 center, Vector2 size)
        {
            var go = new GameObject("Wall");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = SpriteFactory.Square;
            sr.color = WallColor;
            sr.sortingOrder = 1;
            go.AddComponent<BoxCollider2D>().size = Vector2.one;
        }
    }
}
