using Ralphy.Api.Entities.Enums;

namespace Ralphy.Api.Entities
{
    public class Skill : BaseEntity
    {
        public string Name { get; set; } = string.Empty;
        public int Percentage { get; set; }
        public SkillCategory Category { get; set; }
        public int DisplayOrder { get; set; }
    }
}