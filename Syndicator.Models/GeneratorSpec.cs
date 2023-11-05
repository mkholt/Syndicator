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
                .Where(t => t.Namespace == targetNs && (t.IsClass || t.IsEnum)))
            {
                if (type.IsClass)
                {
                    AddInterface(type);
                } else if (type.IsEnum)
                {
                    AddEnum(type, "enums");
                }
            }
        }

        public override void OnBeforeBarrelGeneration(OnBeforeBarrelGenerationArgs args)
        {
            AddBarrel(".", BarrelScope.Files);
            AddBarrel("enums", BarrelScope.Files);
        }
    }
}
