using SAAIC.Domain.Enums;

namespace SAAIC.Application.DTOs.Asistencias;

public record AsistenciaDto(
    int Id,
    int IdReserva,
    string IdUsuario,
    string NombreUsuario,
    DateOnly FechaEvento,
    TimeOnly HoraProgramadaInicio,
    TimeOnly HoraProgramadaFin,
    DateTime? HoraEntrada,
    DateTime? HoraSalida,
    EstadoAsistencia Estado,
    string EstadoDescripcion,
    int MinutosRetardo,
    int MinutosToleranciaAplicados,
    bool MarcoEntrada,
    bool MarcoSalida,
    string? Observaciones,
    bool PuedeJustificarse);

/// <summary>
/// Evento del día del usuario con la información necesaria para marcar entrada/salida.
/// Los campos PuedeMarcar* y Motivo* se calculan con la hora del servidor, así el front no depende del reloj del equipo.
/// </summary>
public record AsistenciaHoyDto(
    int Id,
    int IdReserva,
    string Descripcion,
    string NombreEspacio,
    string NombreCampus,
    TipoReserva TipoReserva,
    string TipoReservaDescripcion,
    DateOnly FechaEvento,
    TimeOnly HoraProgramadaInicio,
    TimeOnly HoraProgramadaFin,
    DateTime? HoraEntrada,
    DateTime? HoraSalida,
    EstadoAsistencia Estado,
    string EstadoDescripcion,
    int MinutosRetardo,
    DateTime AperturaCheckIn,
    DateTime CierreCheckOut,
    bool PuedeMarcarEntrada,
    string? MotivoEntradaNoDisponible,
    bool PuedeMarcarSalida,
    string? MotivoSalidaNoDisponible);

public record JustificarAsistenciaRequestDto(
    string MotivoJustificacion);

public record ConfiguracionSistemaDto(
    int Id,
    int MinutosToleranciaRetardo,
    int MinutosAnticipacionCheckIn,
    bool EnvioAutomaticoReportesActivo,
    TimeOnly HoraEnvioReporteEventos,
    TimeOnly HoraEnvioReporteAsistencia,
    string CorreosDestinatariosReportes);

public record ActualizarConfiguracionAsistenciaRequestDto(
    int MinutosToleranciaRetardo,
    int MinutosAnticipacionCheckIn);

public record ActualizarConfiguracionReportesRequestDto(
    bool EnvioAutomaticoReportesActivo,
    TimeOnly HoraEnvioReporteEventos,
    TimeOnly HoraEnvioReporteAsistencia,
    string? CorreosDestinatariosReportes);
