# Build-Kontext: src/frontend
FROM node:24-alpine AS build
WORKDIR /app
COPY package*.json ./
# Mit Lockfile reproduzierbar (npm ci); ohne Lockfile (erster Start) npm install.
RUN if [ -f package-lock.json ]; then npm ci; else npm install; fi
COPY . .
RUN npm run build
# Einmal stark packen statt bei jedem Abruf neu.
RUN find dist/krypto-steuer/browser -type f \( -name '*.js' -o -name '*.css' -o -name '*.svg' -o -name '*.html' \) -size +1k -exec sh -c 'for f; do gzip -9 -c "$f" > "$f.gz"; done' _ {} +

FROM nginx:1.29-alpine AS runtime
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY security-headers.conf /etc/nginx/security-headers.conf
# Für eine Person genügen zwei Prozesse; sonst startet nginx einen je Prozessorkern.
RUN sed -i 's/^worker_processes .*/worker_processes 2;/' /etc/nginx/nginx.conf
COPY --from=build /app/dist/krypto-steuer/browser /usr/share/nginx/html
EXPOSE 80
