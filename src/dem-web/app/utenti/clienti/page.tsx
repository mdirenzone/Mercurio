import type { Metadata } from "next";
import { CustomersScreen } from "@/components/utenti/customers-screen";

export const metadata: Metadata = { title: "Ruoli cliente" };

export default function CustomersPage() {
  return <CustomersScreen />;
}
