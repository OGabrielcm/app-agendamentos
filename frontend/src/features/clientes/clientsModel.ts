export type Customer = {
  id: string;
  name: string;
  email: string;
  mobile: string;
  active: boolean;
};
export type Service = {
  id: string;
  name: string;
  durationMinutes: number;
  price: number;
  active: boolean;
};

export const customersPath = "/api/v2/particular/clientes";
export const servicesPath = "/api/v2/particular/servicos";
export const durations = [15, 30, 45, 60, 90, 120];
