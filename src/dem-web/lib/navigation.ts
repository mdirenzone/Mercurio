export type RegistryLink = {
  href: string;
  label: string;
  hint: string;
};

export type RegistryGroup = {
  id: string;
  label: string;
  items: RegistryLink[];
};

export const registryGroups: RegistryGroup[] = [
  {
    id: "anagrafiche",
    label: "Anagrafiche",
    items: [
      { href: "/anagrafiche/aziende", label: "Aziende", hint: "Codice, descrizione e stato." },
      { href: "/anagrafiche/stabilimenti", label: "Stabilimenti", hint: "Sedi, caselle e connessione." },
      { href: "/anagrafiche/attori", label: "Attori", hint: "Soggetti collegati a un'azienda." },
      { href: "/anagrafiche/tipi-documento", label: "Tipi documento", hint: "Codici usati nello scambio." },
    ],
  },
  {
    id: "associazioni",
    label: "Associazioni",
    items: [
      {
        href: "/anagrafiche/associazioni",
        label: "Attori e stabilimenti",
        hint: "Quali stabilimenti usa ciascun attore.",
      },
    ],
  },
  {
    id: "utenti",
    label: "Utenti e ruoli",
    items: [
      { href: "/utenti", label: "Utenti", hint: "Anagrafica, stato e password." },
      { href: "/utenti/ruoli", label: "Regole", hint: "Quali regole ha ciascun utente." },
      { href: "/utenti/operatori", label: "Ruoli operatore", hint: "Stabilimenti, attori e flussi." },
      { href: "/utenti/clienti", label: "Ruoli cliente", hint: "Coppie attore e stabilimento." },
    ],
  },
];
