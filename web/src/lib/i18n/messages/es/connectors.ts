import type { Messages } from '../types';

export const connectors: Messages['connectors'] = {
  list: {
    title: 'Conectores',
    newConnector: 'Nuevo conector',
    intro:
      'Un conector es tu propia aplicación en Enable Banking: la clave que demuestra a los bancos que eres tú se queda en nuestro almacén de claves y nunca sale de él. Todos los miembros de la familia ven todos los conectores; tú solo conectas bancos a través del tuyo.',
    empty: 'Todavía no hay conectores.',
    status: {
      PendingKey: 'Falta la clave',
      PendingValidation: 'Pendiente de validación',
      Active: 'Activo',
      Deleted: 'Borrado'
    },
    ownerLine: (owner, mine, created) =>
      `Conector de ${owner ?? 'una persona desconocida'}${mine ? ' (tú)' : ''} · creado el ${created}`,
    usage: (used, capacity, connections) =>
      `${used} / ${capacity} cuentas · ${connections} ${connections === 1 ? 'conexión bancaria' : 'conexiones bancarias'}`,
    continueSetup: 'Continuar la configuración',
    delete: 'Borrar',
    deleteNotice: (connections) =>
      `Esto revoca ${connections} ${connections === 1 ? 'conexión bancaria' : 'conexiones bancarias'} y borra la clave del conector. No se puede deshacer.`,
    keepData: 'Conservar los datos importados',
    deleteData: 'Borrar también los datos importados (cuentas y movimientos)',
    deleteConnector: 'Borrar el conector',
    cancel: 'Cancelar'
  },
  wizard: {
    title: 'Nuevo conector',
    stepsLabel: 'Pasos',
    steps: ['Nombre y capacidad', 'Clave', 'Enable Banking', 'Application ID'],
    name: {
      title: 'Nombre y capacidad',
      description:
        'La capacidad es cuántas cuentas bancarias puede leer el conector (Enable Banking la limita por aplicación).',
      nameLabel: 'Nombre',
      capacityLabel: 'Capacidad',
      continue: 'Continuar'
    },
    key: {
      title: 'Clave',
      description:
        'La clave demuestra a los bancos que las peticiones vienen de ti. Te recomendamos generarla en nuestro almacén: no se puede volver a leer nunca, ni siquiera por nosotros.',
      generate: 'Generar la clave en nuestro almacén (recomendado)',
      alreadyHave: 'Ya tengo una clave privada',
      uploadNotice:
        'Sube la clave privada (PEM) que ya registraste en Enable Banking. Se guarda en el almacén de claves y el archivo no se conserva en ningún otro sitio.',
      fileLabel: 'Archivo de la clave privada',
      import: 'Importar la clave'
    },
    instructions: {
      title: 'Registra el conector en Enable Banking',
      description: 'Hazlo una sola vez en el Control Panel de Enable Banking.',
      download: 'Descarga el certificado público de este conector.',
      downloadButton: 'Descargar certificado (.pem)',
      createBefore: 'Entra en el Control Panel de Enable Banking, crea una aplicación ',
      createEmphasis: 'de producción',
      createAfter:
        ' y elige «upload your own public key» (subir tu propia clave pública). Sube el archivo que acabas de descargar.',
      redirects: 'Añade exactamente estas direcciones de redirección (redirect URLs):',
      redirectLabel: 'Dirección de redirección',
      activate:
        'Activa la aplicación. Enable Banking te muestra entonces su Application ID: lo pegarás en el paso siguiente.'
    },
    application: {
      title: 'Application ID',
      description: 'Lo comprobamos con Enable Banking, firmando la petición con la clave del conector.',
      label: 'Application ID',
      validate: 'Validar'
    },
    done: {
      activeAfter: ' está activo: Enable Banking aceptó la aplicación y la dirección de redirección está registrada.',
      connectBank: 'Conectar un banco',
      back: 'Volver a los conectores'
    },
    notYours: 'Ese conector no es tuyo o no existe.'
  }
};
