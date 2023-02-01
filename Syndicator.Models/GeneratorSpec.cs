using Syndicator.Models.DTO;
using TypeGen.Core.SpecGeneration;

namespace Syndicator.Models
{
    public class GeneratorSpec : GenerationSpec
    {
        public override void OnBeforeGeneration(OnBeforeGenerationArgs args)
        {
            var targetNs = typeof(Feed).Namespace;
            foreach (var type in typeof(GeneratorSpec).Assembly
                .GetTypes()
                .Where(t => t.Namespace == targetNs && t.IsClass))
            {
                AddInterface(type);
            }
        }

        public override void OnBeforeBarrelGeneration(OnBeforeBarrelGenerationArgs args)
        {
            AddBarrel(".", BarrelScope.Files);
        }
    }
}
