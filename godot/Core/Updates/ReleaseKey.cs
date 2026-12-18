namespace GolemFactory.Updates
{
    /// <summary>
    /// The public half of the key that signs releases (docs/updates-design.md decision 4). The release tool's <c>keygen</c>
    /// writes it here; its private half stays on the release PC, outside the repo. Empty, the game installs no update.
    /// </summary>
    public static class ReleaseKey
    {
        public const string Public = "-----BEGIN PUBLIC KEY-----\nMFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEk6h57wbvVrXhQnbU8cHlZ8/+tSrJ\n4EjKm5ojjlDPCR6wawVguUU0oU3hjEoSXyDTotsMumC2dpuaq2U9QgEQhA==\n-----END PUBLIC KEY-----";
    }
}
