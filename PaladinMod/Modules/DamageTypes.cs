using R2API;
using static R2API.DamageAPI;

namespace PaladinMod.Modules
{
    public class DamageTypes
    {
        public static ModdedDamageType LunarKaboom;

        public static void Init()
        {
            LunarKaboom = DamageAPI.ReserveDamageType();
        }
    }
}
