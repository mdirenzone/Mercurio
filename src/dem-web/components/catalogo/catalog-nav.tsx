"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";

const links = [
  { href: "/configurazione/flussi", label: "Flussi" },
  { href: "/configurazione/output", label: "Output" },
  { href: "/configurazione/schemi", label: "Schemi" },
  { href: "/configurazione/json", label: "Profili JSON" },
  { href: "/configurazione/template-excel", label: "Template Excel" },
  { href: "/configurazione/counter", label: "Contatori" },
  { href: "/configurazione/config", label: "Configurazioni globali" },
  { href: "/configurazione/log", label: "Log" },
  { href: "/configurazione/options", label: "Opzioni" },
];

export function CatalogNav() {
  const pathname = usePathname();
  return (
    <nav className="section-nav" aria-label="Configurazione">
      <div className="nav-group">
        <p className="nav-kicker">Configurazione</p>
        <ul>
          {links.map((link) => (
            <li key={link.href}>
              <Link href={link.href} aria-current={pathname === link.href || pathname.startsWith(`${link.href}/`) ? "page" : undefined}>
                {link.label}
              </Link>
            </li>
          ))}
        </ul>
      </div>
    </nav>
  );
}
