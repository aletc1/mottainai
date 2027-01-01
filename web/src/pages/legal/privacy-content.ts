import type { LegalDocumentContent } from './legal-types';

/**
 * The privacy notice, in English and Spanish. It describes what the application does (see docs/architecture.md and docs/enable-banking-client.md): change it
 * together with the behaviour it describes. It holds no personal data of the operator on purpose: the repository is public.
 */
export const privacyContent: LegalDocumentContent = {
  en: {
    title: 'Privacy notice',
    updated: 'Last updated: 1 January 2027',
    intro:
      'Mottainai is a private family-finance application. It is run by an individual for their own personal use and for the family members they invite. It is not offered to the public, it is not a business, and nobody can sign up on their own.',
    sections: [
      {
        heading: 'Who is responsible, and how GDPR applies',
        paragraphs: [
          'The person who runs this instance (the "operator") is responsible for it. You reach them through the person who invited you; the family owner can pass on any request.',
          'The application is used only for personal and household purposes. Processing of that kind is outside the scope of the GDPR (Article 2(2)(c)). The operator nevertheless follows its principles (lawfulness, minimisation, security, storage limits) and honours the rights listed below.'
        ]
      },
      {
        heading: 'What data is processed',
        items: [
          'Sign-in: the identifier that Google or Microsoft gives for you, your display name and your e-mail address. They are shown to you and to the members of your family. The e-mail address is never used to find or link an account. No password is stored: sign-in is only through Google or Microsoft.',
          'Bank data, only after you connect a bank and consent at your bank: account details (type, currency, name or product), balances and transactions (dates, amounts, counterparty names, descriptions, bank codes and merchant category codes). The application only reads data: it cannot make payments or move money.',
          "IBANs are never stored in full: only a masked form (for example ES12 **** **** **** 1234) and a keyed hash that lets the application recognise the same account or an internal transfer. Copies of the bank's original answer are kept with every IBAN masked.",
          'Card statements, only if you upload them: the application reads the file you choose (dates, descriptions and amounts of the card movements), keeps those movements and discards the file. It does not keep the card number or the holder name written in it.',
          'Technical data: a session cookie, and operating logs that contain technical identifiers only (never amounts, IBANs, descriptions or names), plus a security audit trail of administrative actions.'
        ]
      },
      {
        heading: 'What it is used for',
        paragraphs: [
          'To show you and your family an overview of your finances: balances, transactions and categories. There is no advertising, no profiling for third parties, no sale of data and no automated decision that produces legal effects on you.'
        ]
      },
      {
        heading: 'Who receives the data',
        items: [
          'Enable Banking (Finland, European Union), the licensed account-information provider that connects the application to your bank, only after you authorise it at your bank.',
          'Microsoft Azure, which hosts the application and its database in the Spain Central region (European Union).',
          'Google or Microsoft, only when you sign in with them: they learn that you signed in to this application, under their own privacy terms.',
          'An AI assistant such as Claude (Anthropic), only if you connect it yourself from the assistant and consent in this application. It then receives what you ask it to read (transactions, categories, totals), with the bank text marked as untrusted, and can propose changes to how movements are classified that you review before they apply. It never receives bank credentials, tokens for the banks or full IBANs, and you can disconnect it at any time in Account → Connected apps. What it does with the data is governed by its own terms.',
          'The members of your family. By design, every member sees all the data of the family, including accounts connected by other members.',
          'Public market-data providers (Yahoo Finance, Finnhub, Financial Modeling Prep, Wikipedia and Wikidata, OpenFIGI, the European Central Bank and Deutsche Börse), when the application looks up prices, company profiles, descriptions and exchange rates for the instruments of the market explorer. Those requests carry public identifiers only (a ticker, an ISIN or a currency): never your data, your accounts or your portfolio.',
          'The hosts of company logos shown in the market explorer: your browser loads each logo straight from its host, which therefore learns your IP address and that you opened that page. No referrer is sent.',
          'Nobody else. Data is not sold or shared for advertising, and the application is not designed to transfer it outside the European Union, except to an assistant you connect yourself, which may process it elsewhere under its own terms.'
        ]
      },
      {
        heading: 'How long data is kept',
        items: [
          'Sign-in sessions end after 7 days without use and in any case after 30 days.',
          'Bank data is kept while the connection exists and until it is deleted. A bank consent lasts at most the period the bank allows (up to 180 days) and must then be renewed; when it ends, no new data is fetched.',
          'When you ask for deletion or leave the family, your data is deleted. Database backups are kept for 14 days and then disappear.'
        ]
      },
      {
        heading: 'How it is protected',
        items: [
          'All traffic uses HTTPS. The database is not reachable from the internet and does not use passwords.',
          'The keys that authenticate the application with Enable Banking are held in Azure Key Vault and cannot be exported or read, not even by the application.',
          'No access, ID or refresh token is ever sent to your browser: only an encrypted session cookie reaches it.',
          "Access is by invitation only and every family's data is isolated from every other family's."
        ]
      },
      {
        heading: 'Cookies and local storage',
        paragraphs: [
          'Only strictly necessary cookies are used, to keep you signed in and to protect requests against forgery. There are no analytics, advertising or tracking cookies, so there is no cookie banner.',
          'Your browser also keeps up to three things on your device, in its local storage: the language you chose for the application, if you use the market explorer, the currency (euro or dollar) you chose to see prices in, and, if you open the “En el foco” page, the last weekly list you loaded (public market data, the same for everyone, with the date you loaded it) so it can be shown when you are offline. They are never sent to the server and hold no family or bank data; the stored list is removed when you sign out, and clearing the site data removes all of them.'
        ]
      },
      {
        heading: 'Your rights',
        paragraphs: [
          'You can ask to access, correct or delete your data, to restrict or object to its processing, and to receive it in a portable format. You can withdraw a bank consent at any time at your bank or by disconnecting the bank in the application. To use any of these rights, contact the operator through the person who invited you.',
          'If you believe your data is not being handled properly, you can complain to the Spanish data protection authority, the Agencia Española de Protección de Datos (www.aepd.es).'
        ]
      },
      {
        heading: 'Changes',
        paragraphs: ['This notice may change when the application does. The date above shows the latest version.']
      }
    ]
  },
  es: {
    title: 'Aviso de privacidad',
    updated: 'Última actualización: 1 de enero de 2027',
    intro:
      'Mottainai es una aplicación privada de finanzas familiares. La gestiona una persona física para su uso personal y el de los familiares a los que invita. No se ofrece al público, no es un negocio y nadie puede registrarse por su cuenta.',
    sections: [
      {
        heading: 'Quién es el responsable y cómo se aplica el RGPD',
        paragraphs: [
          'La persona que gestiona esta instancia (el «operador») es la responsable. Puedes contactar con ella a través de quien te invitó; el titular de la familia puede trasladarle cualquier solicitud.',
          'La aplicación se usa solo con fines personales y domésticos. Ese tipo de tratamiento queda fuera del ámbito del RGPD (artículo 2.2.c). Aun así, el operador aplica sus principios (licitud, minimización, seguridad, limitación del plazo de conservación) y respeta los derechos que se indican abajo.'
        ]
      },
      {
        heading: 'Qué datos se tratan',
        items: [
          'Inicio de sesión: el identificador que Google o Microsoft facilita sobre ti, tu nombre para mostrar y tu correo electrónico. Se muestran a ti y a los miembros de tu familia. El correo nunca se usa para encontrar ni vincular una cuenta. No se guarda ninguna contraseña: el acceso es solo con Google o Microsoft.',
          'Datos bancarios, solo cuando conectas un banco y das tu consentimiento en él: datos de las cuentas (tipo, divisa, nombre o producto), saldos y movimientos (fechas, importes, nombres de contrapartes, conceptos, códigos del banco y códigos de categoría del comercio). La aplicación solo lee datos: no puede hacer pagos ni mover dinero.',
          'Los IBAN nunca se guardan completos: solo una forma enmascarada (por ejemplo ES12 **** **** **** 1234) y un hash con clave que permite reconocer la misma cuenta o una transferencia interna. Las copias de la respuesta original del banco se guardan con todos los IBAN enmascarados.',
          'Extractos de tarjeta, solo si los subes: la aplicación lee el fichero que eliges (fechas, conceptos e importes de los movimientos de la tarjeta), guarda esos movimientos y descarta el fichero. No guarda el número de tarjeta ni el nombre del titular que figuren en él.',
          'Datos técnicos: una cookie de sesión y registros de funcionamiento que contienen solo identificadores técnicos (nunca importes, IBAN, conceptos ni nombres), además de un registro de auditoría de las acciones administrativas.'
        ]
      },
      {
        heading: 'Para qué se usan',
        paragraphs: [
          'Para mostrarte a ti y a tu familia un resumen de vuestras finanzas: saldos, movimientos y categorías. No hay publicidad, ni perfiles para terceros, ni venta de datos, ni decisiones automatizadas con efectos jurídicos sobre ti.'
        ]
      },
      {
        heading: 'Quién recibe los datos',
        items: [
          'Enable Banking (Finlandia, Unión Europea), el proveedor autorizado de servicios de información sobre cuentas que conecta la aplicación con tu banco, solo después de que lo autorices en tu banco.',
          'Microsoft Azure, que aloja la aplicación y su base de datos en la región España Central (Unión Europea).',
          'Google o Microsoft, solo cuando inicias sesión con ellos: saben que has iniciado sesión en esta aplicación, según sus propias condiciones de privacidad.',
          'Un asistente de IA como Claude (Anthropic), solo si lo conectas tú mismo desde el asistente y das tu consentimiento en esta aplicación. Recibe lo que le pidas que lea (movimientos, categorías, totales), con el texto del banco marcado como no fiable, y puede proponer cambios en la clasificación de los movimientos que revisas antes de que se apliquen. Nunca recibe credenciales bancarias, tokens de los bancos ni IBAN completos, y puedes desconectarlo en cualquier momento en Cuenta → Connected apps (aplicaciones conectadas). Lo que haga con los datos se rige por sus propias condiciones.',
          'Los miembros de tu familia. Por diseño, cada miembro ve todos los datos de la familia, incluidas las cuentas conectadas por otros miembros.',
          'Proveedores públicos de datos de mercado (Yahoo Finance, Finnhub, Financial Modeling Prep, Wikipedia y Wikidata, OpenFIGI, el Banco Central Europeo y Deutsche Börse), cuando la aplicación consulta precios, perfiles de empresa, descripciones y tipos de cambio de los instrumentos del explorador de mercado. Esas consultas llevan solo identificadores públicos (un ticker, un ISIN o una divisa): nunca tus datos, tus cuentas ni tu cartera.',
          'Los servidores de los logotipos de empresas que muestra el explorador de mercado: tu navegador carga cada logotipo directamente de su servidor, que por tanto conoce tu dirección IP y que abriste esa página. No se envía referente.',
          'Nadie más. Los datos no se venden ni se ceden para publicidad, y la aplicación no está pensada para transferirlos fuera de la Unión Europea, salvo a un asistente que conectes tú mismo, que puede tratarlos en otro lugar según sus propias condiciones.'
        ]
      },
      {
        heading: 'Cuánto tiempo se conservan',
        items: [
          'Las sesiones terminan tras 7 días sin uso y, en cualquier caso, a los 30 días.',
          'Los datos bancarios se conservan mientras exista la conexión y hasta que se borren. El consentimiento ante el banco dura, como máximo, el periodo que el banco permita (hasta 180 días) y después hay que renovarlo; al terminar, no se obtienen datos nuevos.',
          'Cuando pides el borrado o sales de la familia, se borran tus datos. Las copias de seguridad de la base de datos se conservan 14 días y después desaparecen.'
        ]
      },
      {
        heading: 'Cómo se protegen',
        items: [
          'Todo el tráfico usa HTTPS. La base de datos no es accesible desde internet y no usa contraseñas.',
          'Las claves que autentican la aplicación ante Enable Banking están en Azure Key Vault y no se pueden exportar ni leer, ni siquiera por la propia aplicación.',
          'Nunca se envía a tu navegador ningún token de acceso, de identidad ni de actualización: solo le llega una cookie de sesión cifrada.',
          'El acceso es solo por invitación y los datos de cada familia están aislados de los de las demás.'
        ]
      },
      {
        heading: 'Cookies y almacenamiento local',
        paragraphs: [
          'Solo se usan cookies estrictamente necesarias, para mantener tu sesión y proteger las peticiones frente a falsificaciones. No hay cookies de analítica, publicidad ni seguimiento, por lo que no hay banner de cookies.',
          'Tu navegador guarda además hasta tres cosas en tu dispositivo, en su almacenamiento local: el idioma que elegiste para la aplicación, si usas el explorador de mercado, la divisa (euro o dólar) en la que elegiste ver los precios, y, si abres la página «En el foco», la última lista semanal que cargaste (datos públicos de mercado, iguales para todos, con la fecha en que la cargaste) para poder mostrarla sin conexión. Nunca se envían al servidor ni contienen datos de la familia ni bancarios; la lista guardada se borra al cerrar la sesión, y todo se elimina al borrar los datos del sitio.'
        ]
      },
      {
        heading: 'Tus derechos',
        paragraphs: [
          'Puedes pedir el acceso, la rectificación o la supresión de tus datos, la limitación o la oposición a su tratamiento y recibirlos en un formato portable. Puedes retirar un consentimiento bancario en cualquier momento en tu banco o desconectando el banco en la aplicación. Para ejercer cualquiera de estos derechos, contacta con el operador a través de quien te invitó.',
          'Si crees que tus datos no se tratan correctamente, puedes presentar una reclamación ante la Agencia Española de Protección de Datos (www.aepd.es).'
        ]
      },
      {
        heading: 'Cambios',
        paragraphs: [
          'Este aviso puede cambiar cuando cambie la aplicación. La fecha de arriba indica la última versión.'
        ]
      }
    ]
  }
};
