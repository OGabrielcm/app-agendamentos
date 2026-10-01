export type CustomerContact = {
  id: string;
  name: string;
  email: string;
  mobile: string;
  active: boolean;
};

type CustomerQuery = {
  data?: readonly CustomerContact[];
  loading: boolean;
  error?: string;
};

export type CustomerDuplicate = {
  customer: CustomerContact;
  emailMatches: boolean;
  mobileMatches: boolean;
};

export function visibleCustomerDuplicates(
  query: CustomerQuery,
  contact: Pick<CustomerContact, "email" | "mobile">,
): CustomerDuplicate[] {
  if (query.loading || query.error || !query.data) return [];
  const email = contact.email.trim().toLowerCase();
  const mobile = contact.mobile.trim();
  const seen = new Set<string>();
  const matches: CustomerDuplicate[] = [];
  for (const customer of query.data) {
    const emailMatches =
      email.length > 0 && customer.email.trim().toLowerCase() === email;
    const mobileMatches =
      mobile.length > 0 && customer.mobile.trim() === mobile;
    if ((emailMatches || mobileMatches) && !seen.has(customer.id)) {
      seen.add(customer.id);
      matches.push({ customer, emailMatches, mobileMatches });
    }
  }
  return matches;
}
