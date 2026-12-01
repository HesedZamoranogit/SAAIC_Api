using SAAIC.Domain.Common;
using SAAIC.Domain.Enums;
using SAAIC.Domain.Exceptions;

namespace SAAIC.Domain.Entities;

/// <summary>
/// Registro de asistencia (entrada, salida, retardos e inasistencias) asociado a una instancia diaria de reservación.
/// En reservas de varios días (Jornada de 1 a 7 días o Semestral), existe un registro de Asistencia por cada día del evento.
/// </summary>
public class Asistencia : BaseEntity
{
    /// <summary>
    /// Minutos después de HoraProgramadaFin durante los cuales todavía se permite registrar la salida (Check-Out).
    /// </summary>
    public const int MinutosGraciaCheckOut = 60;

    public int IdReserva { get; set; }
    public string IdUsuario { get; set; } = string.Empty;

    /// <summary>
    /// Fecha específica del día del evento al que corresponde esta asistencia.
    /// </summary>
    public DateOnly FechaEvento { get; set; }

    public TimeOnly HoraProgramadaInicio { get; set; }
    public TimeOnly HoraProgramadaFin { get; set; }

    /// <summary>
    /// Fecha y hora exacta en que el responsable marcó su entrada (Check-In).
    /// </summary>
    public DateTime? HoraEntrada { get; set; }

    /// <summary>
    /// Fecha y hora exacta en que el responsable marcó su salida (Check-Out).
    /// </summary>
    public DateTime? HoraSalida { get; set; }

    public EstadoAsistencia Estado { get; set; } = EstadoAsistencia.Pendiente;

    /// <summary>
    /// Cantidad de minutos de retraso con respecto a la HoraProgramadaInicio (0 si llegó a tiempo).
    /// </summary>
    public int MinutosRetardo { get; set; }

    /// <summary>
    /// Minutos de tolerancia vigentes en el sistema al momento de evaluar la entrada (auditoría histórica).
    /// </summary>
    public int MinutosToleranciaAplicados { get; set; }

    public string? Observaciones { get; set; }

    // ================= PROPIEDADES CALCULADAS =================

    public bool MarcoEntrada => HoraEntrada.HasValue;
    public bool MarcoSalida => HoraSalida.HasValue;
    public bool AsistenciaCompleta => HoraEntrada.HasValue && HoraSalida.HasValue;

    public DateTime InicioProgramado => FechaEvento.ToDateTime(HoraProgramadaInicio);
    public DateTime FinProgramado => FechaEvento.ToDateTime(HoraProgramadaFin);
    public DateTime CierreCheckOut => FinProgramado.AddMinutes(MinutosGraciaCheckOut);

    public DateTime AperturaCheckIn(int minutosAnticipacionPermitidos) =>
        InicioProgramado.AddMinutes(-minutosAnticipacionPermitidos);

    // ================= VENTANAS DE REGISTRO =================

    /// <summary>
    /// Indica si en este momento se puede registrar la entrada; si no, devuelve el motivo para mostrarlo al usuario.
    /// Es la misma regla que aplica <see cref="RegistrarEntrada"/>.
    /// </summary>
    public bool PuedeRegistrarEntrada(DateTime ahora, int minutosAnticipacionPermitidos, out string? motivo)
    {
        var apertura = AperturaCheckIn(minutosAnticipacionPermitidos);
        motivo = null;

        if (HoraEntrada.HasValue)
            motivo = "Ya se ha registrado la entrada para este día del evento.";
        else if (Estado == EstadoAsistencia.Inasistencia)
            motivo = "No se puede registrar entrada porque el evento ya fue cerrado como inasistencia.";
        else if (DateOnly.FromDateTime(ahora) != FechaEvento)
            motivo = $"Solo puedes registrar la entrada en la fecha programada del evento ({FechaEvento:yyyy-MM-dd}).";
        else if (ahora < apertura)
            motivo = $"Aún es demasiado temprano para registrar la entrada. Puedes marcar desde {minutosAnticipacionPermitidos} minutos antes del inicio ({apertura:HH:mm}).";
        else if (ahora > FinProgramado)
            motivo = $"El horario del evento ({HoraProgramadaInicio:HH:mm} - {HoraProgramadaFin:HH:mm}) ya concluyó; no es posible registrar la entrada.";

        return motivo is null;
    }

    /// <summary>
    /// Indica si en este momento se puede registrar la salida; si no, devuelve el motivo para mostrarlo al usuario.
    /// La salida se permite desde la entrada hasta <see cref="MinutosGraciaCheckOut"/> minutos después del fin programado.
    /// </summary>
    public bool PuedeRegistrarSalida(DateTime ahora, out string? motivo)
    {
        motivo = null;

        if (!HoraEntrada.HasValue)
            motivo = "No puedes registrar la salida sin haber registrado primero la entrada al evento.";
        else if (HoraSalida.HasValue)
            motivo = "Ya se ha registrado la salida para este día del evento.";
        else if (ahora < HoraEntrada.Value)
            motivo = "La hora de salida no puede ser anterior a la hora de entrada registrada.";
        else if (ahora > CierreCheckOut)
            motivo = $"El periodo para registrar la salida terminó a las {CierreCheckOut:HH:mm} ({MinutosGraciaCheckOut} minutos después del fin del evento).";

        return motivo is null;
    }

    // ================= NAVEGACIÓN =================

    public Reserva? Reserva { get; set; }
    public ApplicationUser? Usuario { get; set; }

    // ================= FÁBRICA Y REGLAS DE DOMINIO =================

    /// <summary>
    /// Crea el registro de asistencia inicial (Pendiente) para una instancia diaria de reservación.
    /// </summary>
    public static Asistencia CrearParaInstancia(Reserva instanciaReserva)
    {
        ArgumentNullException.ThrowIfNull(instanciaReserva);

        if (instanciaReserva.EsReservaPadre)
        {
            throw new DomainException("No se puede crear un registro de asistencia sobre una cabecera Padre; la asistencia se registra por cada instancia diaria del evento.");
        }

        return new Asistencia
        {
            Reserva = instanciaReserva,
            IdReserva = instanciaReserva.Id,
            IdUsuario = instanciaReserva.IdUsuario,
            FechaEvento = instanciaReserva.FechaInicio,
            HoraProgramadaInicio = instanciaReserva.HoraInicio,
            HoraProgramadaFin = instanciaReserva.HoraFin,
            Estado = EstadoAsistencia.Pendiente,
            CreatedBy = instanciaReserva.IdUsuario
        };
    }

    /// <summary>
    /// Registra la entrada (Check-In) del responsable en el día del evento, evaluando si está en tiempo o con retardo
    /// según los minutos de tolerancia configurados en el sistema.
    /// </summary>
    /// <param name="fechaHoraRegistro">Fecha y hora actual del servidor (local de la sede/campus).</param>
    /// <param name="minutosToleranciaRetardo">Minutos configurados antes de considerar retardo.</param>
    /// <param name="minutosAnticipacionPermitidos">Minutos antes de la hora de inicio en que ya se permite marcar entrada.</param>
    public void RegistrarEntrada(
        DateTime fechaHoraRegistro,
        int minutosToleranciaRetardo,
        int minutosAnticipacionPermitidos = 30)
    {
        if (minutosToleranciaRetardo < 0)
            throw new DomainException("El tiempo de tolerancia para retardo no puede ser negativo.");

        if (!PuedeRegistrarEntrada(fechaHoraRegistro, minutosAnticipacionPermitidos, out var motivo))
            throw new DomainException(motivo!);

        var inicioProgramadoDateTime = InicioProgramado;

        HoraEntrada = fechaHoraRegistro;
        MinutosToleranciaAplicados = minutosToleranciaRetardo;

        var limiteToleranciaDateTime = inicioProgramadoDateTime.AddMinutes(minutosToleranciaRetardo);
        var diferenciaMinutos = (int)Math.Floor((fechaHoraRegistro - inicioProgramadoDateTime).TotalMinutes);

        MinutosRetardo = Math.Max(0, diferenciaMinutos);

        if (fechaHoraRegistro <= limiteToleranciaDateTime)
        {
            Estado = EstadoAsistencia.Presente;
        }
        else
        {
            Estado = EstadoAsistencia.Retardo;
            Observaciones = $"Entrada con retardo de {MinutosRetardo} min (tolerancia configurada: {minutosToleranciaRetardo} min).";
        }

        UpdatedAt = DateTime.UtcNow;
        UpdatedBy = IdUsuario;
    }

    /// <summary>
    /// Registra la salida (Check-Out) del responsable en el día del evento.
    /// </summary>
    public void RegistrarSalida(DateTime fechaHoraRegistro)
    {
        if (!PuedeRegistrarSalida(fechaHoraRegistro, out var motivo))
            throw new DomainException(motivo!);

        HoraSalida = fechaHoraRegistro;
        UpdatedAt = DateTime.UtcNow;
        UpdatedBy = IdUsuario;
    }

    /// <summary>
    /// Marca automáticamente como Inasistencia cuando el evento concluyó y el responsable nunca registró entrada.
    /// </summary>
    public void MarcarInasistencia(string? motivo = null, string ejecutadoPor = "SYSTEM")
    {
        if (HoraEntrada.HasValue)
        {
            throw new DomainException("No se puede marcar inasistencia porque el usuario sí registró su entrada.");
        }

        Estado = EstadoAsistencia.Inasistencia;
        Observaciones = string.IsNullOrWhiteSpace(motivo)
            ? "Inasistencia: No se registró entrada durante el periodo del evento."
            : motivo.Trim();
        UpdatedAt = DateTime.UtcNow;
        UpdatedBy = ejecutadoPor;
    }

    /// <summary>
    /// Longitud máxima del motivo de justificación (Observaciones admite 500 caracteres en total).
    /// </summary>
    public const int MaximoCaracteresMotivoJustificacion = 300;

    private const int MaximoCaracteresObservaciones = 500;

    /// <summary>
    /// Indica si la asistencia se puede justificar: un Retardo, una Inasistencia, o un Pendiente cuyo evento ya
    /// terminó sin entrada (todavía no lo cierra el corte diario, pero en la práctica es una falta).
    /// </summary>
    public bool PuedeJustificarse(DateTime ahora) =>
        Estado == EstadoAsistencia.Retardo ||
        Estado == EstadoAsistencia.Inasistencia ||
        (Estado == EstadoAsistencia.Pendiente && !HoraEntrada.HasValue && ahora > FinProgramado);

    /// <summary>
    /// Justifica un retardo o una inasistencia. Lo hace el propio responsable o un Administrador.
    /// El estado pasa a Justificada (no a Presente): se conservan la hora de entrada, los minutos de retardo
    /// y la observación original, y se agrega el motivo.
    /// </summary>
    public void Justificar(string usuarioEjecutorId, string motivoJustificacion, bool porAdministrador, DateTime ahora)
    {
        if (string.IsNullOrWhiteSpace(motivoJustificacion))
            throw new DomainException("Debe proporcionar un motivo para justificar la asistencia.");

        var motivo = motivoJustificacion.Trim();
        if (motivo.Length > MaximoCaracteresMotivoJustificacion)
            throw new DomainException($"El motivo de la justificación no puede superar {MaximoCaracteresMotivoJustificacion} caracteres.");

        if (Estado == EstadoAsistencia.Justificada)
            throw new DomainException("Esta asistencia ya fue justificada.");

        if (!PuedeJustificarse(ahora))
            throw new DomainException("Solo se pueden justificar retardos e inasistencias de eventos que ya concluyeron.");

        var autor = porAdministrador ? "Administrador" : "Responsable";
        var justificacion = $"Justificada por {autor}: {motivo}";
        var observacionesNuevas = string.IsNullOrWhiteSpace(Observaciones)
            ? justificacion
            : $"{Observaciones} | {justificacion}";

        Estado = EstadoAsistencia.Justificada;
        // Si no cabe todo, se recorta la observación original y se conserva completo el motivo
        Observaciones = observacionesNuevas.Length <= MaximoCaracteresObservaciones
            ? observacionesNuevas
            : observacionesNuevas[^MaximoCaracteresObservaciones..];
        UpdatedAt = DateTime.UtcNow;
        UpdatedBy = usuarioEjecutorId;
    }
}
