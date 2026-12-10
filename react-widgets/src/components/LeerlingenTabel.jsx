export default function LeerlingenTabel({ leerlingen, onVerwijder }) {
  if (leerlingen.length === 0) {
    return (
      <div className="alert alert-info">
        Geen ingeschreven leerlingen gevonden voor deze filterinstellingen.
      </div>
    );
  }

  return (
    <table className="table table-bordered align-middle mt-2">
      <thead className="table-light">
        <tr>
          <th>#</th>
          <th>Leerling</th>
          <th>Groep</th>
          <th>Route</th>
          <th>Afstand</th>
          <th>Status</th>
          <th>Acties</th>
        </tr>
      </thead>
      <tbody>
        {leerlingen.map((item) => (
          <tr key={item.id}>
            <td>{item.id}</td>
            <td><strong>{item.leerlingNaam}</strong></td>
            <td>{item.groep}</td>
            <td>{item.route || '-'}</td>
            <td>{item.afstandKm ? `${item.afstandKm} km` : '-'}</td>
            <td><span className="badge bg-secondary">{item.status}</span></td>
            <td>
              <a href={`/School/Details/${item.id}`} className="btn btn-sm btn-outline-primary me-2">
                Details
              </a>
              <button
                type="button"
                className="btn btn-sm btn-outline-danger"
                onClick={() => onVerwijder(item.id, item.leerlingNaam)}
              >
                Verwijder
              </button>
            </td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}