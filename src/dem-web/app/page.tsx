import type { Metadata } from "next";
import Link from "next/link";
import { registryGroups } from "@/lib/navigation";

export const metadata: Metadata = {
  title: "Home",
};

export default function HomePage() {
  return (
    <div className="home-board">
      <header className="home-intro">
        <h1>Home</h1>
        <p>
          Consulta e aggiorna aziende, stabilimenti, attori e tipi documento. Le associazioni collegano ogni attore agli stabilimenti. Utenti, regole e ruoli di operatore e cliente sono nel gruppo dedicato.
        </p>
      </header>
      <div className="home-columns">
        {registryGroups.map((group) => (
          <section className="home-panel" key={group.id} aria-labelledby={`home-${group.id}`}>
            <h2 id={`home-${group.id}`}>{group.label}</h2>
            <ul>
              {group.items.map((item) => (
                <li key={item.href}>
                  <Link href={item.href}>
                    <strong>{item.label}</strong>
                    <span>{item.hint}</span>
                  </Link>
                </li>
              ))}
            </ul>
          </section>
        ))}
      </div>
    </div>
  );
}
