namespace AppAjuntament.Models.Cursets
{
    /// <summary>
    /// Conjunt de cursets dels quals només es pot assistir a un (p. ex. "Pilates 2026-27":
    /// el de dilluns i el de dimarts). Es crea un sol cop i els cursets el trien d'una llista,
    /// perquè no hi hagi variants d'escriptura del mateix grup.
    /// </summary>
    public class GrupExclusiu
    {
        public int Id { get; set; }
        public string Nom { get; set; } = string.Empty;

        public virtual ICollection<Curset> Cursets { get; set; } = new List<Curset>();
    }
}
