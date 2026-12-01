using Server.MirDatabase;

namespace Server.MirObjects.Monsters
{
    /// <summary>
    /// 巨魔炸弹手，AI=90（经典 Mir2 怪物类TrollBomber）
    /// </summary>
    public class TrollBomber : AxeSkeleton
    {
        protected internal TrollBomber(MonsterInfoRunItem info)
            : base(info)
        {
        }

        protected override void CompleteRangeAttack(IList<object> data)
        {
            MapObject target = (MapObject)data[0];
            int damage = (int)data[1];
            DefenceType defence = (DefenceType)data[2];

            if (target == null || !target.IsAttackTarget(this) || target.CurrentMap != CurrentMap || target.Node == null) return;

            List<MapObject> targets = FindAllTargets(2, target.CurrentLocation);

            if (targets.Count == 0) return;

            for (int i = 0; i < targets.Count; i++)
            {
                targets[i].Attacked(this, targets[i] == target ? damage : damage / 2, defence);
            }
        }
    }
}
