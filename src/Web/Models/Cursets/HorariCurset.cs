namespace AppAjuntament.Models.Cursets
{
    /// <summary>
    /// Una franja horària setmanal d'un curset (p. ex. "Dilluns 10:00–11:00"). Un curset
    /// en pot tenir més d'una: diversos dies i, fins i tot, més d'una classe el mateix dia
    /// en horaris diferents.
    /// </summary>
    public class HorariCurset
    {
        public int Id { get; set; }

        public int CursetId { get; set; }
        public virtual Curset? Curset { get; set; }

        /// <summary>0=Diumenge..6=Dissabte, com System.DayOfWeek.</summary>
        public DayOfWeek DiaSetmana { get; set; }

        public TimeSpan HoraInici { get; set; }
        public TimeSpan? HoraFi { get; set; }
    }
}
