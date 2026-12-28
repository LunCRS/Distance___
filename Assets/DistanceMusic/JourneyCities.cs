using System.Linq;
using DistanceNorth;

namespace DistanceMusic {
    // Journey extends the 34 original destinations without renumbering North.
    public static class JourneyCities {
        public static readonly City[] All=CityCatalog.All.Concat(new[]{
            new City(1850147, "东京", 35.68950, 139.69171),
            new City(1835848, "首尔", 37.56600, 126.97840),
            new City(1880252, "新加坡", 1.28967, 103.85007),
            new City(1609350, "曼谷", 13.75398, 100.50144),
            new City(2643743, "伦敦", 51.50853, -0.12574),
            new City(2179537, "惠灵顿", -41.28664, 174.77557)
        }).ToArray();
        public static int Find(int id)=>System.Array.FindIndex(All,c=>c.Id==id);
    }
}
