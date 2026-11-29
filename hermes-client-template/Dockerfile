FROM nousresearch/hermes-agent:v0.23.4@sha256:ef0650d523ee1b5ab32c779acabc446d9936869a9932591553688a62bcf0c42f

USER root
COPY --chmod=0755 hermes-client-template/bootstrap.sh /opt/client-bootstrap/bootstrap.sh
COPY hermes-client-template/config.yaml.template /opt/client-bootstrap/config.yaml
COPY hermes-client-template/SOUL.md.template /opt/client-bootstrap/SOUL.md
COPY hermes-client-template/SOUL_DEMO.md.template /opt/client-bootstrap/SOUL_DEMO.md
COPY hermes-client-template/config-comitiva.yaml.template /opt/client-bootstrap/config-comitiva.yaml
COPY hermes-client-template/SOUL_COMITIVA.md.template /opt/client-bootstrap/SOUL_COMITIVA.md
ENTRYPOINT ["/opt/client-bootstrap/bootstrap.sh"]
