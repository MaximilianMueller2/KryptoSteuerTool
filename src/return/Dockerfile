# Nimmt den Browser nach der Anmeldung bei der Bank auf https://localhost in Empfang und schickt ihn in die App.
# Enable Banking erlaubt nur https-Adressen, die App selbst läuft ohne. Das Zertifikat erzeugt die API (ReturnCertificate).
FROM nginx:1.31-alpine
RUN sed -i 's/^worker_processes .*/worker_processes 1;/' /etc/nginx/nginx.conf
COPY nginx.conf /etc/nginx/conf.d/default.conf
EXPOSE 443
