using Server.MirDatabase;
namespace Server.MirObjects.Monsters
{
    /// <summary>
    /// 虫袋蛆/囊虫，AI=12（经典 Mir2 怪物类BugBagMaggot）
    /// </summary>
    public class BugBagMaggot : MonsterObject
    {
        protected override bool CanMove { get { return false; } }

        protected internal BugBagMaggot(MonsterInfoRunItem info) : base(info)
        {
            Direction = MirDirection.Up;
        }

        public override void Turn(MirDirection dir)
        {
        }
        public override bool Walk(MirDirection dir) { return false; }

        protected override bool InAttackRange()
        {
            return CurrentMap == Target.CurrentMap && Functions.InRange(CurrentLocation, Target.CurrentLocation, Globals.DataRange);
        }

        protected override void Attack()
        {
            ShockTime = 0;

            if (!Target.IsAttackTarget(this))
            {
                Target = null;
                return;
            }

            if (SlaveList.Count >= 20) return;       
            
            MonsterObject spawn = GetMonster(Envir.GetMonsterInfo(Settings.BugBatName));

            if (spawn == null) return;

            Broadcast(new global::Web_Mir2.Shared.Protocol.sc_ObjectAttack { ObjectID = ObjectID, Direction = (int)(Direction), Location = ProtoConv.PPoint(CurrentLocation )});

            ActionTime = Envir.Time + 300;
            AttackTime = Envir.Time + 3000;

            spawn.Target = Target;
            spawn.ActionTime = Envir.Time + 1000;
            CurrentMap.ActionList.Add(new DelayedAction(DelayedType.Spawn, Envir.Time + 500, spawn, CurrentLocation, this));
        }

        protected override void ProcessRoam() { }
    }
}
