using Server.MirDatabase;
using Server.MirEnvir;
namespace Server.MirObjects.Monsters
{
    /// <summary>
    /// 年长犰狳，AI=125（经典 Mir2 怪物类ArmadilloElder）
    /// </summary>
    public class ArmadilloElder : Armadillo
    {
        protected internal ArmadilloElder(MonsterInfoRunItem info)
            : base(info)
        {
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

            ActionTime = Envir.Time + 300;
            AttackTime = Envir.Time + AttackSpeed;

            switch (Envir.Random.Next(0, 6))
            {
                case 0:
                    {
                        Retreat();
                        _runAway = true;
                    }
                    break;
                case 1:
                    {
                        Broadcast(new global::Web_Mir2.Shared.Protocol.sc_ObjectAttack { ObjectID = ObjectID, Direction = (int)(Direction), Location = ProtoConv.PPoint(CurrentLocation), Type = 1 });
                        int damage = GetAttackPower(Stats[Stat.MinDC], Stats[Stat.MaxDC]);
                        if (damage == 0) return;

                        Target.Pushed(this, Direction, 2);
                    }
                    break;
                default:
                    {
                        Broadcast(new global::Web_Mir2.Shared.Protocol.sc_ObjectAttack { ObjectID = ObjectID, Direction = (int)(Direction), Location = ProtoConv.PPoint(CurrentLocation )});
                        int damage = GetAttackPower(Stats[Stat.MinDC], Stats[Stat.MaxDC]) * 2;
                        if (damage == 0) return;

                        DelayedAction action = new DelayedAction(DelayedType.Damage, Envir.Time + 400, Target, damage, DefenceType.ACAgility);
                        ActionList.Add(action);
                    }
                    break;
            }
        }

        protected override void CompleteRangeAttack(IList<object> data)
        {
            //Retreat attack does no damage
        }
    }
}
