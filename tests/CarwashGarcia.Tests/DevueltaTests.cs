using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;

namespace CarwashGarcia.Tests;

/// <summary>Lo que se devuelve al cliente cuando paga en efectivo. No se guarda: solo se muestra al cobrar.</summary>
public class DevueltaTests
{
    [Theory]
    [InlineData("1000", 1000)]
    [InlineData("1,000", 1000)] // coma de miles, no decimal
    [InlineData("1,000.50", 1000.50)]
    [InlineData("1,234,567", 1234567)]
    [InlineData("150,50", 150.50)]
    [InlineData(" 1 000 ", 1000)]
    public void Lee_el_monto_recibido(string texto, double esperado)
    {
        Assert.True(Devuelta.TryLeer(texto, out var v));
        Assert.Equal((decimal)esperado, v);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("-500")]
    [InlineData("0")]
    [InlineData("10.555")]
    public void Un_monto_vacio_o_invalido_no_da_aviso(string? texto)
    {
        Assert.False(Devuelta.TryLeer(texto, out _));
        Assert.Null(Devuelta.Aviso(texto, MetodoPago.Efectivo, 600m));
    }

    [Theory]
    [InlineData("1,000", "Recibido RD$1,000.00 · Devuelva RD$400.00.")]
    [InlineData("600", "Recibido RD$600.00 · Sin devuelta.")]
    [InlineData("500", "Recibido RD$500.00 · Faltan RD$100.00.")]
    public void El_aviso_dice_cuanto_devolver(string texto, string esperado) =>
        Assert.Equal(esperado, Devuelta.Aviso(texto, MetodoPago.Efectivo, 600m));

    [Theory]
    [InlineData(MetodoPago.Tarjeta)]
    [InlineData(MetodoPago.Transferencia)]
    public void Solo_hay_devuelta_en_efectivo(MetodoPago metodo) => Assert.Null(Devuelta.Aviso("1000", metodo, 600m));
}
