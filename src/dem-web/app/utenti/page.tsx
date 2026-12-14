import type { Metadata } from "next";
import { UsersScreen } from "@/components/utenti/users-screen";

export const metadata: Metadata = { title: "Utenti" };

export default function UsersPage() {
  return <UsersScreen />;
}
