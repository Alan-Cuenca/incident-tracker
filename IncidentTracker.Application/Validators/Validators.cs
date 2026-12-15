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
