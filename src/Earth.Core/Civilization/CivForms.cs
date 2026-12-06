using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Earth.Contracts;
using Earth.Contracts.World;

namespace Earth.Core.Civilization
{
    public sealed class PoliticalForm
    {
        public string Id { get; set; } = "";

        public string NameKo { get; set; } = "";

        public List<CivStage> Stages { get; set; } = new List<CivStage>();

        public double Centralization { get; set; }

        public double Participation { get; set; }

        /// <summary>Relative chance of being the form a regime change brings.</summary>
        public double RevolutionWeight { get; set; } = 1;
    }

    public sealed class MilitaryForm
    {
        public string Id { get; set; } = "";

        public string NameKo { get; set; } = "";

        public List<CivStage> Stages { get; set; } = new List<CivStage>();

        public double Professionalism { get; set; }

        public double Mobilization { get; set; }
    }

    /// <summary>The political and military forms each civilization stage may have (plan 4f-3b). Claude's draft; tunable.</summary>
    public sealed class CivForms
    {
        public List<PoliticalForm> Political { get; set; } = new List<PoliticalForm>();

        public List<MilitaryForm> Military { get; set; } = new List<MilitaryForm>();

        public IReadOnlyList<PoliticalForm> PoliticalAt(CivStage s)
        {
            return Political.Where(f => f.Stages.Contains(s)).ToList();
        }

        public IReadOnlyList<MilitaryForm> MilitaryAt(CivStage s)
        {
            return Military.Where(f => f.Stages.Contains(s)).ToList();
        }

        public PoliticalForm? PoliticalById(string id)
        {
            return Political.FirstOrDefault(f => f.Id == id);
        }

        public MilitaryForm? MilitaryById(string id)
        {
            return Military.FirstOrDefault(f => f.Id == id);
        }

        public static CivForms Load(string path)
        {
            var forms = JsonContracts.Load<CivForms>(File.ReadAllText(path), path);
            var file = Path.GetFileName(path);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var f in forms.Political)
            {
                var where = "political '" + f.Id + "'";
                CheckEntry(file, where, f.Id, f.Stages, ids);
                CheckLevel(file, where, "centralization", f.Centralization);
                CheckLevel(file, where, "participation", f.Participation);
                if (!(f.RevolutionWeight >= 0))
                {
                    throw new ContractException(file, where + ": revolutionWeight must be >= 0, got " + f.RevolutionWeight);
                }
            }

            ids.Clear();
            foreach (var f in forms.Military)
            {
                var where = "military '" + f.Id + "'";
                CheckEntry(file, where, f.Id, f.Stages, ids);
                CheckLevel(file, where, "professionalism", f.Professionalism);
                CheckLevel(file, where, "mobilization", f.Mobilization);
            }

            foreach (CivStage s in Enum.GetValues(typeof(CivStage)))
            {
                if (forms.PoliticalAt(s).Count == 0)
                {
                    throw new ContractException(file, "political: no form for stage " + s);
                }

                if (forms.MilitaryAt(s).Count == 0)
                {
                    throw new ContractException(file, "military: no form for stage " + s);
                }
            }

            return forms;
        }

        private static void CheckEntry(string file, string where, string id, List<CivStage> stages, HashSet<string> ids)
        {
            if (id.Length == 0 || !ids.Add(id))
            {
                throw new ContractException(file, where + ": id is empty or repeated");
            }

            if (stages.Count == 0)
            {
                throw new ContractException(file, where + ": stages is empty");
            }
        }

        private static void CheckLevel(string file, string where, string field, double value)
        {
            if (!(value >= 0 && value <= 1))
            {
                throw new ContractException(file, where + ": " + field + " must be in [0,1], got " + value);
            }
        }

        public static CivForms Default()
        {
            const CivStage P = CivStage.Prehistory, M = CivStage.Medieval, E = CivStage.EarlyModern, Mo = CivStage.Modern, C = CivStage.Contemporary, F = CivStage.Future;
            var f = new CivForms();
            void Pol(string id, string ko, double c, double p, double w, params CivStage[] s)
            {
                f.Political.Add(new PoliticalForm { Id = id, NameKo = ko, Stages = s.ToList(), Centralization = c, Participation = p, RevolutionWeight = w });
            }

            void Mil(string id, string ko, double pro, double mob, params CivStage[] s)
            {
                f.Military.Add(new MilitaryForm { Id = id, NameKo = ko, Stages = s.ToList(), Professionalism = pro, Mobilization = mob });
            }

            Pol("tribe", "부족", 0.15, 0.60, 1, P);
            Pol("chiefdom", "족장제", 0.35, 0.35, 1, P);
            Pol("kingdom", "왕정", 0.50, 0.15, 1, M, E);
            Pol("feudal_monarchy", "봉건 왕정", 0.25, 0.20, 1, M);
            Pol("empire", "제국", 0.75, 0.10, 0.5, M, E, Mo);
            Pol("theocracy", "신정", 0.60, 0.15, 0.5, M, E, C);
            Pol("city_republic", "도시 공화정", 0.30, 0.50, 0.5, M, E);
            Pol("absolute_monarchy", "절대 왕정", 0.85, 0.10, 1, E);
            Pol("constitutional_monarchy", "입헌 군주정", 0.55, 0.60, 1, Mo, C);
            Pol("republic", "공화정", 0.55, 0.60, 1, E, Mo, C, F);
            Pol("democracy", "민주정", 0.50, 0.85, 1.5, Mo, C, F);
            Pol("dictatorship", "독재", 0.85, 0.05, 1, Mo, C, F);
            Pol("one_party", "일당 국가", 0.85, 0.20, 1, Mo, C, F);
            Pol("technocracy", "기술 관료제", 0.70, 0.40, 1, F);

            Mil("warband", "전사 무리", 0.30, 0.30, P);
            Mil("levy", "징집민", 0.20, 0.20, M, E);
            Mil("feudal_host", "봉건군", 0.45, 0.15, M);
            Mil("mercenary", "용병", 0.65, 0.10, M, E);
            Mil("standing_army", "상비군", 0.70, 0.15, E, Mo, C);
            Mil("conscription", "징병제", 0.50, 0.50, Mo, C);
            Mil("professional", "직업군", 0.85, 0.10, C, F);
            Mil("automated", "자동화군", 0.95, 0.05, F);
            return f;
        }
    }
}
