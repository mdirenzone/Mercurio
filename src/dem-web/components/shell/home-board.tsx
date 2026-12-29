"use client";

import Link from "next/link";
import { canConfigure } from "@/lib/auth";
import { visibleRegistryGroups } from "@/lib/navigation";

export function HomeBoard() {
  return (
    <div className="home-board">
      <header className="home-intro">
        <h1>Home</h1>
        <p>
          {canConfigure()
            ? "Consulta e aggiorna aziende, stabilimenti, attori e tipi documento. Le associazioni collegano ogni attore agli stabilimenti."
            : "Consulta le trasmissioni dei flussi che ti sono assegnati."}
        </p>
      </header>
      <div className="home-columns">
        {visibleRegistryGroups().map((group) => (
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
