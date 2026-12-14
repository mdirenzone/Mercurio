namespace Dem.Infrastructure.Oracle;

/// <summary>
/// Unico punto in cui i nomi delle procedure Oracle verranno scritti.
/// Restano vuoti finché il collega non consegna il contratto: non vanno indovinati.
/// </summary>
public static class ProcedureNames
{
    public static class Companies
    {
        public static readonly string? List;
        public static readonly string? Find;
        public static readonly string? Create;
        public static readonly string? Update;
    }

    public static class DocumentTypes
    {
        public static readonly string? List;
        public static readonly string? Find;
        public static readonly string? Create;
        public static readonly string? Update;
    }

    public static class Actors
    {
        public static readonly string? List;
        public static readonly string? Find;
        public static readonly string? Create;
        public static readonly string? Update;
    }

    public static class Plants
    {
        public static readonly string? List;
        public static readonly string? Find;
        public static readonly string? Create;
        public static readonly string? Update;
    }

    public static class ActorPlants
    {
        public static readonly string? Get;
        public static readonly string? Replace;
    }
}
