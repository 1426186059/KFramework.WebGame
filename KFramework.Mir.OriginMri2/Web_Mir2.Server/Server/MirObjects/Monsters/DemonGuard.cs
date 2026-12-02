using Server.MirDatabase;
using Server.MirEnvir;
namespace Server.MirObjects.Monsters
{
    /// <summary>
    /// 恶魔守卫，AI=104（经典 Mir2 怪物类DemonGuard）
    /// </summary>
    public class DemonGuard : ZumaMonster
    {
        public uint RevivalCount;
        public int LifeCount;
        public long RevivalTime, DieTime;

        public override uint Experience
        {
            // 配置已无经验字段：基于等级公式算出的 base.Experience 按复活次数递减。
            get { return base.Experience * (100 - (25 * RevivalCount)) / 100; }
        }

        protected internal DemonGuard(MonsterInfoRunItem info)
            : base(info)
        {
            RevivalCount = 0;
            LifeCount = Envir.Random.Next(3);
        }

        protected override void Attack()
        {
            if (!Target.IsAttackTarget(this))
            {
                Target = null;
                return;
            }

            ShockTime = 0;

            ActionTime = Envir.Time + 300;
            AttackTime = Envir.Time + AttackSpeed;

            Direction = Functions.DirectionFromPoint(CurrentLocation, Target.CurrentLocation);

            if (Envir.Random.Next(3) > 0)
            {
                Broadcast(new global::Web_Mir2.Shared.Protocol.sc_ObjectAttack { ObjectID = ObjectID, Direction = (int)(Direction), Location = ProtoConv.PPoint(CurrentLocation )});
                int damage = GetAttackPower(Stats[Stat.MinDC], Stats[Stat.MaxDC]);
                if (damage == 0) return;

                DelayedAction action = new DelayedAction(DelayedType.Damage, Envir.Time + 300, Target, damage, DefenceType.ACAgility);
                ActionList.Add(action);
            }
            else
            {
                Broadcast(new global::Web_Mir2.Shared.Protocol.sc_ObjectAttack { ObjectID = ObjectID, Direction = (int)(Direction), Location = ProtoConv.PPoint(CurrentLocation), Type = 1 });
                int damage = GetAttackPower(Stats[Stat.MinMC], Stats[Stat.MaxMC]);
                if (damage == 0) return;

                DelayedAction action = new DelayedAction(DelayedType.Damage, Envir.Time + 300, Target, damage, DefenceType.ACAgility);
                ActionList.Add(action);

            }

        }

        public override void Die()
        {
            DieTime = Envir.Time;
            RevivalTime = (4 + Envir.Random.Next(20)) * 1000;
            base.Die();
        }

        protected override void ProcessAI()
        {
            if (Dead && Envir.Time > DieTime + RevivalTime && RevivalCount < LifeCount)
            {
                RevivalCount++;

                int newhp = (int)(Stats[Stat.HP] * (100 - (25 * RevivalCount)) / 100);
                Revive(newhp, false);
            }

            base.ProcessAI();
        }
    }
}
