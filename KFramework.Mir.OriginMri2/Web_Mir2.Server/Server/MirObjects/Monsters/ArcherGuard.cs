using Server.MirDatabase;
namespace Server.MirObjects.Monsters
{
    /// <summary>
    /// 弓箭守卫，AI=113（经典 Mir2 怪物类ArcherGuard）
    /// </summary>
    public class ArcherGuard : Guard
    {
        protected internal ArcherGuard(MonsterInfoRunItem info)
            : base(info)
        {

        }

        protected override bool CanMove
        {
            get { return false; }
        }

        protected override void Attack()
        {
            if (!Target.IsAttackTarget(this))
            {
                Target = null;
                return;
            }

            ShockTime = 0;

            Direction = Functions.DirectionFromPoint(CurrentLocation, Target.CurrentLocation);
            Broadcast(new global::Web_Mir2.Shared.Protocol.sc_ObjectRangeAttack { ObjectID = ObjectID, Direction = (int)(Direction), Location = ProtoConv.PPoint(CurrentLocation), TargetID = Target.ObjectID });

            ActionTime = Envir.Time + 300;
            AttackTime = Envir.Time + AttackSpeed;

            int damage = GetAttackPower(Stats[Stat.MinDC], Stats[Stat.MaxDC]);

            if (Target.Race != ObjectType.Player) damage = int.MaxValue;

            if (damage == 0) return;

            ProjectileAttack(damage);
        }
    }
}
