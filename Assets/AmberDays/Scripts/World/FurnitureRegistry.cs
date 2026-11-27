using System.Collections.Generic;

namespace AmberDays.World
{
    /// <summary>씬에 있는 가구를 id로 찾기 위한 정적 목록.</summary>
    public static class FurnitureRegistry
    {
        static readonly List<FurnitureInstance> all = new List<FurnitureInstance>();

        public static IReadOnlyList<FurnitureInstance> All => all;

        public static void Register(FurnitureInstance f)
        {
            if (!all.Contains(f)) all.Add(f);
            CollisionWorld.MarkDirty();
        }

        public static void Unregister(FurnitureInstance f)
        {
            all.Remove(f);
            CollisionWorld.MarkDirty();
        }

        public static FurnitureInstance Get(string id)
        {
            foreach (var f in all)
                if (f.id == id) return f;
            return null;
        }
    }
}
