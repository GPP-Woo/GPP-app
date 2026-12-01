using System.Text.Json.Serialization;

namespace ODPC.Features.InzageProcedures
{
    public class InzageProcedure
    {
        public Guid Uuid { get; set; }
        public Guid Publicatie { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? UrlBekendmaking { get; set; }
        public required string Toelichting { get; set; }
        public required BeschikbaarRechtsmiddel BeschikbaarRechtsmiddel { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? UrlReactieformulier { get; set; }
        public DateOnly DatumBeginInzagetermijn { get; set; }
        public DateOnly DatumEindeInzagetermijn { get; set; }
        public bool AutomatischIntrekken { get; set; }
    }

    [JsonConverter(typeof(JsonStringEnumConverter<BeschikbaarRechtsmiddel>))]
    public enum BeschikbaarRechtsmiddel
    {
        [JsonStringEnumMemberName("zienswijze")]
        Zienswijze,
        [JsonStringEnumMemberName("bezwaar")]
        Bezwaar,
        [JsonStringEnumMemberName("ander")]
        Ander
    }
}
