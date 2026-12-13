import type { Messages } from '../types';

export const auth: Messages['auth'] = {
  roles: { Member: 'Miembro', Owner: 'Propietario' },
  continueWith: (provider) => `Continuar con ${provider}`,
  signingInUnavailable: 'Ahora mismo no se puede iniciar sesión.',
  login: {
    title: 'Iniciar sesión',
    description: 'Usa la cuenta con la que te invitaron. No hay ninguna contraseña que recordar.',
    invitationOnly: 'El acceso es solo por invitación. Si no tienes ninguna, pídesela a quien lleva tu familia.'
  },
  invite: {
    title: 'Te han invitado',
    description: 'Elige la cuenta que quieres usar. Más adelante podrás añadir la otra desde la página de tu cuenta.',
    joiningBefore: 'Te unes a ',
    joiningAs: ' como ',
    validUntil: (date) => `. La invitación es válida hasta el ${date}.`,
    reopen: 'Si tardas más de unos 15 minutos, vuelve a abrir el enlace.'
  },
  mfa: {
    title: 'Activa la verificación en dos pasos o una llave de acceso',
    body: 'Cualquiera que pueda iniciar sesión en tu cuenta de Google o Microsoft puede abrir esta aplicación, y Mottainai no puede exigirte un segundo paso. Protege esas cuentas con la verificación en dos pasos o con una llave de acceso (passkey): '
  }
};
