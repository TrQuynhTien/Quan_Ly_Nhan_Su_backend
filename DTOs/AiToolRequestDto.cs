using System.Text.Json.Serialization;
using System.Text.Json;

namespace QuanLyNhanSu.API.DTOs
{
    public class AiToolRequestDto
    {
        [JsonPropertyName("tool")]
        public string Tool {get; set;} ="";

        [JsonPropertyName("arguments")]
        public Dictionary<string, JsonElement> Arguments {get; set;} = new();

        [JsonPropertyName("employeeReference")]
        public string EmployeeReference {get; set;} = "none";

        [JsonPropertyName("periodReference")]
        public string PeriodReference {get; set;} = "none";
    }
}