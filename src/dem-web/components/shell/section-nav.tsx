"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { visibleRegistryGroups } from "@/lib/navigation";

export function SectionNav() {
  const pathname = usePathname();

  return (
    <nav className="section-nav" aria-label="Sezioni">
      {visibleRegistryGroups().map((group) => (
        <div className="nav-group" key={group.id}>
          <p className="nav-kicker">{group.label}</p>
          <ul>
            {group.items.map((section) => {
              const current = pathname === section.href;
              return (
                <li key={section.href}>
                  <Link href={section.href} aria-current={current ? "page" : undefined}>
                    {section.label}
                  </Link>
                </li>
              );
            })}
          </ul>
        </div>
      ))}
    </nav>
  );
}
