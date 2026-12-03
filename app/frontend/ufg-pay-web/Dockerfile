FROM node:22-alpine AS build
WORKDIR /app

COPY package*.json ./
RUN npm ci

COPY . .
RUN npm run build -- --configuration production

FROM nginx:1.27-alpine AS final

# Porta padrão 80 (Docker Compose) e substituível por PORT=8080 no Google Cloud Run
ENV PORT=80 \
    API_GATEWAY_URL="" \
    NGINX_ENVSUBST_FILTER="^(PORT)$"

COPY --from=build /app/dist/ufg-pay-web/browser /usr/share/nginx/html
COPY nginx.conf /etc/nginx/templates/default.conf.template

# Gera /env.js dinamicamente no boot do contêiner a partir da variável API_GATEWAY_URL do painel do GCP
RUN printf '#!/bin/sh\nset -e\ncat <<EOF > /usr/share/nginx/html/env.js\nwindow.__UFGPAY_CONFIG__ = {\n  apiUrl: "${API_GATEWAY_URL:-}"\n};\nEOF\n' > /docker-entrypoint.d/40-generate-env.sh \
    && chmod +x /docker-entrypoint.d/40-generate-env.sh

EXPOSE 80 8080
CMD ["nginx", "-g", "daemon off;"]
