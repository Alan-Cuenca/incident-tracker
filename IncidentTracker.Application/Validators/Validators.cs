using FluentValidation;
using IncidentTracker.Application.DTOs;

namespace IncidentTracker.Application.Validators;

public class CreateTicketDtoValidator : AbstractValidator<CreateTicketDto>
{
    public const int MaxTitulo = 200;
    public const int MaxDescripcion = 4000;

    public CreateTicketDtoValidator()
    {
        RuleFor(x => x.Titulo)
            .NotEmpty().WithMessage("El título es obligatorio")
            .MaximumLength(MaxTitulo).WithMessage($"El título no puede superar {MaxTitulo} caracteres");

        RuleFor(x => x.Descripcion)
            .NotEmpty().WithMessage("La descripción es obligatoria")
            .MaximumLength(MaxDescripcion).WithMessage($"La descripción no puede superar {MaxDescripcion} caracteres");

        RuleFor(x => x.CatalogoServicioId)
            .GreaterThan(0).WithMessage("Selecciona un servicio del catálogo");

        RuleFor(x => x.Prioridad)
            .IsInEnum().WithMessage("La prioridad no es válida");
    }
}

public class CreateUsuarioDtoValidator : AbstractValidator<CreateUsuarioDto>
{
    public CreateUsuarioDtoValidator()
    {
        RuleFor(x => x.IdentityUserId).NotEmpty().MaximumLength(450);
        RuleFor(x => x.Nombres).NotEmpty().WithMessage("Los nombres son obligatorios").MaximumLength(100);
        RuleFor(x => x.Apellidos).NotEmpty().WithMessage("Los apellidos son obligatorios").MaximumLength(100);
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("El correo es obligatorio")
            .EmailAddress().WithMessage("El correo no es válido")
            .MaximumLength(256);
        RuleFor(x => x.Telefono).MaximumLength(30);
        RuleFor(x => x.Departamento).MaximumLength(100);
        RuleFor(x => x.Cargo).MaximumLength(100);
    }
}

public class UpdateUsuarioDtoValidator : AbstractValidator<UpdateUsuarioDto>
{
    public UpdateUsuarioDtoValidator()
    {
        RuleFor(x => x.Nombres).NotEmpty().WithMessage("Los nombres son obligatorios").MaximumLength(100);
        RuleFor(x => x.Apellidos).NotEmpty().WithMessage("Los apellidos son obligatorios").MaximumLength(100);
        RuleFor(x => x.Telefono).MaximumLength(30);
        RuleFor(x => x.Departamento).MaximumLength(100);
        RuleFor(x => x.Cargo).MaximumLength(100);
    }
}

public class SaveSlaDtoValidator : AbstractValidator<SaveSlaDto>
{
    public const int MaxHoras = 24 * 365;

    public SaveSlaDtoValidator()
    {
        RuleFor(x => x.Nombre).NotEmpty().WithMessage("El nombre es obligatorio")
            .MaximumLength(100).WithMessage("El nombre no puede superar 100 caracteres");
        RuleFor(x => x.Descripcion).NotEmpty().WithMessage("La descripción es obligatoria")
            .MaximumLength(500).WithMessage("La descripción no puede superar 500 caracteres");
        RuleFor(x => x.TiempoRespuestaHoras).InclusiveBetween(1, MaxHoras)
            .WithMessage("El tiempo de primera respuesta debe ser de al menos 1 hora");
        RuleFor(x => x.TiempoResolucionHoras).InclusiveBetween(1, MaxHoras)
            .WithMessage("El tiempo de resolución debe ser de al menos 1 hora");
        RuleFor(x => x).Must(x => x.TiempoRespuestaHoras <= x.TiempoResolucionHoras)
            .When(x => x.TiempoRespuestaHoras > 0 && x.TiempoResolucionHoras > 0)
            .WithMessage("La primera respuesta no puede tardar más que la resolución");
        RuleFor(x => x.PrioridadAplicable).IsInEnum().WithMessage("La prioridad no es válida");
    }
}

public class SaveServicioDtoValidator : AbstractValidator<SaveServicioDto>
{
    public SaveServicioDtoValidator()
    {
        RuleFor(x => x.Nombre).NotEmpty().WithMessage("El nombre es obligatorio")
            .MaximumLength(150).WithMessage("El nombre no puede superar 150 caracteres");
        RuleFor(x => x.Descripcion).NotEmpty().WithMessage("La descripción es obligatoria")
            .MaximumLength(1000).WithMessage("La descripción no puede superar 1000 caracteres");
        RuleFor(x => x.Area).NotEmpty().WithMessage("El área es obligatoria")
            .MaximumLength(100).WithMessage("El área no puede superar 100 caracteres");
        RuleFor(x => x.ResponsableId).GreaterThan(0).WithMessage("Selecciona un responsable");
        RuleFor(x => x.SlaId).GreaterThan(0).WithMessage("Selecciona un SLA");
    }
}

public class SaveArticuloDtoValidator : AbstractValidator<SaveArticuloDto>
{
    public const int MaxContenido = 20000;

    public SaveArticuloDtoValidator()
    {
        RuleFor(x => x.Titulo).NotEmpty().WithMessage("El título es obligatorio")
            .MaximumLength(200).WithMessage("El título no puede superar 200 caracteres");
        RuleFor(x => x.Contenido).NotEmpty().WithMessage("El contenido es obligatorio")
            .MaximumLength(MaxContenido).WithMessage($"El contenido no puede superar {MaxContenido} caracteres");
        RuleFor(x => x.Categoria).NotEmpty().WithMessage("La categoría es obligatoria")
            .MaximumLength(100).WithMessage("La categoría no puede superar 100 caracteres");
        RuleFor(x => x.PalabrasClave).MaximumLength(500).WithMessage("Las palabras clave no pueden superar 500 caracteres");
    }
}
