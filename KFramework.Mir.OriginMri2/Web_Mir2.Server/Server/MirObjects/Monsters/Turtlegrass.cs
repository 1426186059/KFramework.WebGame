using Server.MirDatabase;
using Server.MirEnvir;
namespace Server.MirObjects.Monsters
{
    /// <summary>
    /// 龟背草，AI=173（经典 Mir2 怪物类TurtleGrass）
    /// </summary>
    public class TurtleGrass : ZumaMonster
    {
        protected internal TurtleGrass(MonsterInfoRunItem info)
            : base(info)
        {
        }

        protected override bool InAttackRange()
        {
            if (Target.CurrentMap != CurrentMap) return false;
            if (Target.CurrentLocation == CurrentLocation) return false;

            int x = Math.Abs(Target.CurrentLocation.X - CurrentLocation.X);
            int y = Math.Abs(Target.CurrentLocation.Y - CurrentLocation.Y);

            if (x > 2 || y > 2) return false;

            return (x <= 1 && y <= 1) || (x == y || x % 2 == y % 2);
        }

        protected override void Attack()
        {
            ShockTime = 0;

            if (!Target.IsAttackTarget(this))
            {
                Target = null;
                return;
            }

            Direction = Functions.DirectionFromPoint(CurrentLocation, Target.CurrentLocation);

            ActionTime = Envir.Time + 300;
            AttackTime = Envir.Time + AttackSpeed;

            if (Envir.Random.Next(4) > 0)
            {
                base.Attack();
            }
            else
            {
                Broadcast(new global::Web_Mir2.Shared.Protocol.sc_ObjectAttack { ObjectID = ObjectID, Direction = (int)(Direction), Location = ProtoConv.PPoint(CurrentLocation), Type = 1 });

                int damage = GetAttackPower(Stats[Stat.MinDC], Stats[Stat.MaxDC]);

                SinglePushAttack(damage, DefenceType.AC);
            }
        }   
    }
}

