using System;
using System.Collections.Generic;
using System.Linq;
using NSR10.Core;
using NSR10.Core.Modelos;
using NSR10.EtabsAdapter.Modelos;
using NSR10.Plugin.UI;

namespace NSR10.Plugin;

/// <summary>Severidad para una recomendación: ordena su aparición en la lista.</summary>
public enum NivelRecomendacion { Critico, Advertencia, Sugerencia, Informativo }

/// <summary>Una recomendación/observación del motor normativo del plugin.</summary>
/// <param name="Nivel">Criticidad.</param>
/// <param name="Titulo">Encabezado corto (≤ 70 car.).</param>
/// <param name="Mensaje">Explicación con el por qué.</param>
/// <param name="ComoCorregir">Qué debería hacer el ingeniero. Puede ser multilínea.</param>
/// <param name="Referencia">Numeral NSR-10 o referencia bibliográfica.</param>
public sealed record Recomendacion(
    NivelRecomendacion Nivel,
    string Titulo,
    string Mensaje,
    string ComoCorregir,
    string Referencia)
{
    public Severidad Severidad => Nivel switch
    {
        NivelRecomendacion.Critico     => Severidad.Error,
        NivelRecomendacion.Advertencia => Severidad.Aviso,
        NivelRecomendacion.Sugerencia  => Severidad.Info,
        _                              => Severidad.Neutro,
    };
}

/// <summary>Reglas de pre-vuelo y de modelación recomendadas para un modelo ETABS que va a
/// ser revisado contra la NSR-10. Cada regla se apoya solo en lo que el plugin ya sabe leer
/// (pisos, casos, modal, FHE, irregularidades). Reglas que dependen de APIs no verificadas
/// (Mass Source, Section Modifiers, DiaphragmType, P-Δ) quedan documentadas al final y se
/// añadirán en una segunda iteración con lectura confirmada.</summary>
public static class Recomendador
{
    public static IReadOnlyList<Recomendacion> Evaluar(EstadoPlugin estado)
    {
        var lista = new List<Recomendacion>();

        // 1. Modelo guardado (prerrequisito para respaldo .EDB).
        string ruta = TryGet(() => estado.Sesion.GetRutaModelo(), "");
        if (string.IsNullOrWhiteSpace(ruta))
            lista.Add(new Recomendacion(NivelRecomendacion.Critico,
                "Modelo sin guardar",
                "El archivo .EDB aún no está en disco. El plugin no puede crear el respaldo " +
                "obligatorio antes de aplicar el ajuste.",
                "File → Save As. Elige una carpeta con nombre del proyecto; el plugin creará " +
                "<modelo>_preAjusteNSR10_<fecha>.EDB.",
                "Reglas del plugin"));

        // 2. Sitio definido.
        if (estado.Municipio is null)
            lista.Add(new Recomendacion(NivelRecomendacion.Critico,
                "Municipio no seleccionado",
                "Sin municipio no hay Aa/Av y no es posible generar el espectro NSR-10 A.2.6.",
                "Pestaña 1 — Sitio. Teclea las primeras letras del municipio; el autocomplete " +
                "mostrará la coincidencia con su código DANE.",
                "A.2.3"));

        if (estado.Suelo == TipoSuelo.F)
            lista.Add(new Recomendacion(NivelRecomendacion.Critico,
                "Suelo F requiere estudio particular",
                "El perfil F exige análisis específicos de respuesta de sitio (A.2.10). El plugin " +
                "no puede proponer Fa/Fv ni espectro de forma automática.",
                "Encarga un estudio A.2.10 y usa su espectro personalizado como función en ETABS.",
                "A.2.10"));

        // 3. Casos presentes.
        int rs = estado.CasosDetectados.Count(c => c.Tipo == TipoCaso.Espectral);
        bool hayModal = estado.CasosDetectados.Any(c => c.Tipo == TipoCaso.Modal);
        bool hayQuake = estado.CasosDetectados.Any(c => c.Tipo == TipoCaso.EstaticoSismico);

        if (!hayModal)
            lista.Add(new Recomendacion(NivelRecomendacion.Critico,
                "Falta caso Modal",
                "Sin modal no hay T_modal y el plugin no puede identificar la dirección fundamental.",
                "Define Modal → Eigen (o Ritz con cargas UX/UY/UZ) con al menos 12 modos. Para " +
                "edificios altos o irregulares pide 3× el nº de pisos y verifica ΣU ≥ 90 %.",
                "A.5.4.2"));

        if (rs < 2)
            lista.Add(new Recomendacion(NivelRecomendacion.Critico,
                $"Casos espectrales insuficientes ({rs})",
                "A.5 exige análisis dinámico modal espectral en ambas direcciones.",
                "Crea dos casos Response Spectrum: uno con U1 (Dir X) y otro con U2 (Dir Y). " +
                "Usa la misma función espectral (elástica con R aplicado en combinaciones).",
                "A.5"));

        if (!hayQuake)
            lista.Add(new Recomendacion(NivelRecomendacion.Sugerencia,
                "Sin patrón Quake estático",
                "Tener casos estáticos sísmicos (FHE) facilita la auditoría cuando el dinámico " +
                "difiere mucho del estático. El plugin igualmente calcula Vs analíticamente.",
                "Añade Load Patterns tipo Quake (User Coefficient con C y k calculados en la " +
                "pestaña FHE) para visualizar el perfil de fuerzas estáticas.",
                "A.4"));

        // 4. Participaciones modales.
        if (hayModal)
        {
            try
            {
                var modos = estado.Analisis.GetParticipacionesModales(estado.CasoModal);
                if (modos.Count > 0)
                {
                    double sumX = modos.Last().SumUX;
                    double sumY = modos.Last().SumUY;
                    if (sumX < 0.9 || sumY < 0.9)
                        lista.Add(new Recomendacion(NivelRecomendacion.Advertencia,
                            $"ΣU inferior al 90 % (X={sumX:P1}, Y={sumY:P1})",
                            "NSR-10 A.5.4.2 exige que la suma acumulada de participación modal " +
                            "efectiva alcance el 90 % en cada dirección antes de calcular V_din.",
                            "Aumenta el número de modos o cambia a Ritz vectors con cargas UX/UY/UZ. " +
                            "Si el modelo es muy rígido verticalmente, confirma que UZ no está " +
                            "consumiendo modos innecesarios.",
                            "A.5.4.2"));

                    if (modos.Count < 3 * Math.Max(1, estado.Pisos.Count - 1))
                        lista.Add(new Recomendacion(NivelRecomendacion.Sugerencia,
                            "Pocos modos solicitados",
                            $"El modelo reportó {modos.Count} modos para {estado.Pisos.Count - 1} pisos.",
                            "Regla práctica: pide ≈ 3 × nº de pisos modos. Es gratis y asegura ΣU ≥ 90 %.",
                            "A.5.4.2"));

                    // Si T_modalX ≈ T_modalY, puede indicar modos cruzados sin diafragma rígido.
                    if (estado.TModalX > 0 && estado.TModalY > 0)
                    {
                        double rel = Math.Abs(estado.TModalX - estado.TModalY)
                                     / Math.Max(estado.TModalX, estado.TModalY);
                        if (rel < 0.02)
                            lista.Add(new Recomendacion(NivelRecomendacion.Sugerencia,
                                "T_modal X ≈ T_modal Y",
                                $"TX = {estado.TModalX:F3} s, TY = {estado.TModalY:F3} s. Modelos " +
                                "con diafragmas de membrana suelen cruzar modos y producir pares con " +
                                "igual período pero sin dirección clara.",
                                "Verifica que las losas estén como Rigid Diaphragm (o Semi-Rigid) y " +
                                "revisa que el modo UX tenga participación > 60 %.",
                                "A.3.6"));
                    }
                }
            }
            catch { /* la pestaña Modal ya avisa */ }
        }

        // 5. Comparación Vs ↔ V_din cuando se tienen ambos.
        if (estado.Fhe is not null && estado.Irregularidades is not null
            && !string.IsNullOrEmpty(estado.CasoRsX) && !string.IsNullOrEmpty(estado.CasoRsY))
        {
            try
            {
                var vdinX = estado.Analisis.GetReaccionBase(estado.CasoRsX).FxKn;
                var vdinY = estado.Analisis.GetReaccionBase(estado.CasoRsY).FyKn;
                var calc = AjusteDinamico.Calcular(
                    estado.Fhe.X.VsKn, vdinX, estado.Fhe.Y.VsKn, vdinY, estado.Irregularidades.EsIrregular);

                double peor = Math.Max(calc.X.Factor, calc.Y.Factor);
                if (calc.X.RequiereIncremento || calc.Y.RequiereIncremento)
                    lista.Add(new Recomendacion(NivelRecomendacion.Advertencia,
                        $"Ajuste dinámico requerido (factor peor = {peor:F3})",
                        "El cortante dinámico está por debajo del objetivo A.5.4.5 " +
                        $"({(estado.Irregularidades.EsIrregular ? "90" : "80")} % de Vs).",
                        "Pestaña 6 — Ajuste → 'Aplicar ajuste'. El plugin respalda el .EDB, escala " +
                        "los SF de los RS y re-analiza automáticamente.",
                        "A.5.4.5"));

                if (peor > 2.0)
                    lista.Add(new Recomendacion(NivelRecomendacion.Advertencia,
                        "Factor de ajuste muy alto (> 2.0)",
                        "Un factor > 2 suele indicar que la función espectral cargada en ETABS no " +
                        "es la elástica, que hay modos faltantes, o que la masa es incorrecta.",
                        "Antes de aplicar el ajuste revisa: (a) la función Spectrum en ETABS debería " +
                        "coincidir con el espectro NSR-10 generado aquí (pestaña 4); (b) la masa " +
                        "debe ser la sísmica (D + 25 % L típico); (c) ΣU ≥ 90 %.",
                        "A.5.4"));
            }
            catch { /* el aviso lo da la pestaña Ajuste */ }
        }

        // 6. Masa plausible.
        if (estado.MasaKg > 0 && estado.Pisos.Count > 1)
        {
            double masaPorPiso = estado.MasaKg / (estado.Pisos.Count - 1);
            // Rango sanitario: 10 ton a 2000 ton por piso. Fuera de eso es casi seguro un error.
            if (masaPorPiso < 10_000 || masaPorPiso > 2_000_000)
                lista.Add(new Recomendacion(NivelRecomendacion.Advertencia,
                    "Masa por piso fuera de rango usual",
                    $"Promedio {masaPorPiso / 1000:N1} ton/piso. Edificios en Colombia suelen " +
                    "estar entre 60 y 1200 ton/piso.",
                    "Revisa el Mass Source en ETABS: debería incluir D y la fracción pertinente de L " +
                    "(típicamente 25 %) y Specified Loads, no 'From Element'.",
                    "A.4.3"));
        }

        // 7. Grupo IV + Zona ALTA + sistema "Otros".
        if (estado.Municipio is not null && estado.Municipio.Zona == ZonaAmenaza.ALTA
            && estado.Grupo == GrupoUso.IV)
            lista.Add(new Recomendacion(NivelRecomendacion.Advertencia,
                "Edificación indispensable en zona de amenaza alta",
                "Grupo IV en Zona Alta exige análisis dinámico modal espectral y, usualmente, " +
                "revisión por desempeño adicional.",
                "Verifica que el espectro use I = 1.50, que el sistema estructural esté dentro de " +
                "los permitidos para Zona Alta (Tabla A.3-3), y considera un chequeo de desempeño.",
                "A.3.1 · A.2.5"));

        if (estado.SistemaSismico.Nombre.ToLowerInvariant().Contains("otros")
            && estado.Municipio is not null && estado.Municipio.Zona == ZonaAmenaza.ALTA
            && estado.HnMetros > 15)
            lista.Add(new Recomendacion(NivelRecomendacion.Sugerencia,
                "Sistema 'Otros' con edificación alta en Zona Alta",
                "Ct = 0.049 y α = 0.75 ('Otros') es muy conservador en período. Para pórticos " +
                "en concreto o acero hay valores más ajustados.",
                "Revisa en A.4.2-1 el sistema real: pórticos resistentes a momento, muros, dual, etc. " +
                "Elegirlo correctamente afecta Ta y, por tanto, el Sa(T) usado.",
                "A.4.2-1"));

        // 8. Ordenar por severidad.
        return lista
            .OrderBy(r => (int)r.Nivel)
            .ThenBy(r => r.Titulo, StringComparer.CurrentCulture)
            .ToList();
    }

    // Pendientes para siguiente iteración (requieren confirmar firmas en el CHM v23.2):
    //   · P-Δ activo en Analysis Options (recomendado para edificios > 10 pisos).
    //   · Mass Source: que incluya la combinación sísmica correcta.
    //   · Modificadores de inercia (A.3.1.3) por defecto en columnas, vigas, muros, losas.
    //   · Tipo de diafragma: Rigid vs. Membrane para cada losa.
    //   · Excentricidad accidental 5 % en patrones Quake.
    //   · Método de combinación modal CQC (vs. SRSS/ABS).
    //   · Combinaciones con 0.3 ortogonal cuando hay 5P o estructuras no paralelas.

    private static T TryGet<T>(Func<T> f, T fallback) { try { return f(); } catch { return fallback; } }
}
