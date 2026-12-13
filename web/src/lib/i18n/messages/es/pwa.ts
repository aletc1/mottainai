import type { Messages } from '../types';

export const pwa: Messages['pwa'] = {
  install: {
    text: 'Instala Mottainai en este dispositivo para abrirla como cualquier otra aplicación.',
    button: 'Instalar'
  },
  ios: {
    title: 'Añade Mottainai a tu pantalla de inicio',
    tap: 'En Safari, toca',
    share: 'Compartir',
    then: ' y luego',
    addToHome: 'Añadir a pantalla de inicio'
  },
  offline: {
    banner:
      'Estás sin conexión. Mottainai no guarda datos financieros en este dispositivo, así que las cifras volverán cuando vuelva la conexión.',
    title: 'Estás sin conexión',
    body: 'Mottainai necesita conexión para mostrar tus finanzas. No se guarda ningún dato financiero en este dispositivo, así que no hay nada que leer hasta que vuelvas a estar en línea.',
    retry: 'Reintentar'
  }
};
