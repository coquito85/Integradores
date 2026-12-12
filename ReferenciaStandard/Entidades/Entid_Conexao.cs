using System;
using System.Collections.Generic;

namespace ReferenciaStandard.Entidades
{
    public sealed class ConnectionProfile
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = "";
        public string ProviderKey { get; set; } = "";
        public string Mode { get; set; } = "fields";
        public Dictionary<string, string> Fields { get; set; } = new Dictionary<string, string>();
        public string RawConnectionString { get; set; } = "";

        public ConnectionProfile Clone()
        {
            return new ConnectionProfile
            {
                Id = Id,
                Name = Name,
                ProviderKey = ProviderKey,
                Mode = Mode,
                Fields = new Dictionary<string, string>(Fields),
                RawConnectionString = RawConnectionString
            };
        }
    }
}