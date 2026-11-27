namespace NSR10.Core.Modelos;

/// <summary>Tipo de perfil de suelo según NSR-10, A.2.4. El perfil F requiere estudio
/// particular (A.2.10) y no es admisible como entrada automática.</summary>
public enum TipoSuelo { A, B, C, D, E, F }

/// <summary>Grupo de uso según NSR-10, A.2.5. Determina el coeficiente de importancia I.</summary>
public enum GrupoUso { I, II, III, IV }

/// <summary>Zona de amenaza sísmica (tabla NSR-10 A.2.3-2, columna informativa en el CSV).</summary>
public enum ZonaAmenaza { BAJA, INTERMEDIA, ALTA }

/// <summary>Categoría de disipación de energía del sistema sismo-resistente (NSR-10 A.3.1):
/// DMI (mínima), DMO (moderada) y DES (especial). Combinado con el sistema estructural y la
/// zona de amenaza, determina el valor de R₀ (A.3-1 a A.3-4) y las limitaciones de altura.</summary>
public enum CategoriaDisipacion { DMI, DMO, DES }

/// <summary>Dirección principal del edificio.</summary>
public enum Direccion { X, Y }

/// <summary>Opción para el período que alimenta el coeficiente estático C y el exponente k
/// de los patrones estáticos de ETABS. La hoja Excel de referencia usa TModal; el PROMPT
/// expone ambos para trazabilidad.</summary>
public enum OpcionTParaCyK { TDef, TModal }

/// <summary>Códigos de irregularidades NSR-10 A.3.3.</summary>
public enum CodigoIrregularidad
{
    Irreg_1aP, Irreg_1bP, Irreg_2P, Irreg_3P, Irreg_4P, Irreg_5P,
    Irreg_1aA, Irreg_1bA, Irreg_2A, Irreg_3A, Irreg_4A,
    Irreg_5aA, Irreg_5bA,
    AusenciaRedundancia,
}
