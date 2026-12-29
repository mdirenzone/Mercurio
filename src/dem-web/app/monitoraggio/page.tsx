import type { Metadata } from "next";
import { MonitoringScreen } from "@/components/monitoraggio/monitoring-screen";
import "./monitoring.css";

export const metadata: Metadata = { title: "Data flows monitoring" };

export default function MonitoringPage() {
  return <MonitoringScreen />;
}
