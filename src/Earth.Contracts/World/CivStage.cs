namespace Earth.Contracts.World
{
    /// <summary>
    /// A civilization's own development stage. Independent of the world clock's Era:
    /// one civilization can be Modern while another is still Prehistory.
    /// </summary>
    public enum CivStage
    {
        Prehistory,
        Medieval,
        EarlyModern,
        Modern,
        Contemporary,
        Future,
    }
}
