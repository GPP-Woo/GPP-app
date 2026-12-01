using System.Text.Json.Serialization;

namespace ODPC.Features.InzageProcedures
{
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
