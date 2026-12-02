using Server.MirDatabase;
namespace Server.MirObjects.Monsters
{
    /// <summary>
    /// 龙卷风，AI=83（经典 Mir2 怪物类Tornado）：特殊对象
    /// </summary>
    public class Tornado : MonsterObject
    {
        private const byte AttackRange = 5;

        protected internal Tornado(MonsterInfoRunItem info)
            : base(info)
        {
        }

        protected override bool InAttackRange()
        {
            return CurrentMap == Target.CurrentMap && Functions.InRange(CurrentLocation, Target.CurrentLocation, AttackRange);
        }

        protected override void Attack()
        {
            if (!Target.IsAttackTarget(this))
            {
                Target = null;
                return;
            }

            Direction = Functions.DirectionFromPoint(CurrentLocation, Target.CurrentLocation);
            bool ranged = CurrentLocation == Target.CurrentLocation || !Functions.InRange(CurrentLocation, Target.CurrentLocation, 1);

            if (!ranged)
            {
                base.Attack();
            }
            else
            {
                Broadcast(new global::Web_Mir2.Shared.Protocol.sc_ObjectRangeAttack { ObjectID = ObjectID, Direction = (int)(Direction), Location = ProtoConv.PPoint(CurrentLocation), Type = 0 });

                List<MapObject> targets = FindAllTargets(AttackRange, CurrentLocation, false);

                if (targets.Count == 0) return;

                for (int i = 0; i < targets.Count; i++)
                {
                    MirDirection dir = Functions.DirectionFromPoint(targets[i].CurrentLocation, CurrentLocation);
                    int dist = Functions.MaxDistance(targets[i].CurrentLocation, CurrentLocation);

                    targets[i].Pushed(this, dir, dist - 1);
                }
            }

            ShockTime = 0;
            ActionTime = Envir.Time + 300;
            AttackTime = Envir.Time + AttackSpeed;
        }
    }
}
